using Daqeeqa.Application.Identity;
using Daqeeqa.Application.Time;
using Daqeeqa.Domain.Identity;
using Daqeeqa.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Daqeeqa.Infrastructure.Identity;

public sealed class PostgresSessionService(DaqeeqaDbContext db, IClock clock) : ISessionService
{
    private DateTimeOffset CanonicalNow() { var utc = clock.UtcNow.ToUniversalTime(); return utc.AddTicks(-(utc.Ticks % 10)); }

    private async Task<bool> IsEligible(Guid userId, AuthAudience audience, CancellationToken ct)
    {
        if (!Enum.IsDefined(audience)) return false;
        var role = AudiencePolicy.RoleCode(audience);
        return await (from user in db.Set<User>()
                      join membership in db.Set<UserRole>() on user.Id equals membership.UserId
                      join r in db.Set<Role>() on membership.RoleId equals r.Id
                      where user.Id == userId && user.Status == "Active" && r.Code == role
                      select user.Id).AnyAsync(ct);
    }

    private Task LockFamily(Guid family, CancellationToken ct) =>
        db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({family.ToString("N")}, 1))", ct);

    private (Session Row, SessionTokens Tokens) Create(Guid userId, AuthAudience audience, Guid family,
        DateTimeOffset now, DateTimeOffset expiry)
    {
        var access = SessionTokenProtector.Generate(true);
        var refresh = SessionTokenProtector.Generate(false);
        var row = new Session(userId, audience, family, SessionTokenProtector.Digest(refresh, false)!,
            SessionTokenProtector.Digest(access, true)!, now, expiry);
        return (row, new(access, refresh, row.AccessExpiresAt!.Value, row.ExpiresAt));
    }

    public async Task<SessionTokens?> IssueForVerifiedUserAsync(Guid userId, AuthAudience audience, CancellationToken ct)
    {
        // Join an enclosing verified-login transaction, otherwise own a transaction.
        await using var transaction = db.Database.CurrentTransaction is null
            ? await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted,ct) : null;
        await IdentityWriteLocks.User(db,userId,ct);
        if (!await IsEligible(userId, audience, ct)) return null;
        var now = CanonicalNow();
        var created = Create(userId, audience, Guid.NewGuid(), now, now.Add(Session.RefreshLifetime));
        db.Set<Session>().Add(created.Row);
        await db.SaveChangesAsync(ct);
        if (transaction is not null) await transaction.CommitAsync(ct);
        return created.Tokens;
    }

    public async Task<SessionTokens?> RefreshAsync(string refreshToken, AuthAudience audience, CancellationToken ct)
    {
        var digest = SessionTokenProtector.Digest(refreshToken, false);
        if (digest is null || !Enum.IsDefined(audience)) return null;
        await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted, ct);
        var row = await db.Set<Session>().SingleOrDefaultAsync(s => s.TokenHash == digest && s.Audience == audience, ct);
        if (row?.FamilyId is not { } family) return null;
        await IdentityWriteLocks.User(db,row.UserId,ct);
        await LockFamily(family, ct);
        await db.Entry(row).ReloadAsync(ct);
        var now = CanonicalNow();
        if (row.RotatedAt.HasValue)
        {
            // Reuse of a rotated refresh token revokes the whole family, including its newest token.
            await RevokeFamily(family, now, ct);
            await transaction.CommitAsync(ct);
            return null;
        }
        if (!row.CanRefresh(audience, now) || !await IsEligible(row.UserId, audience, ct)) return null;
        row.Rotate(now);
        var created = Create(row.UserId, audience, family, now, row.ExpiresAt);
        db.Set<Session>().Add(created.Row);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return created.Tokens;
    }

    public async Task<SessionPrincipal?> AuthenticateAsync(string accessToken, AuthAudience audience, CancellationToken ct)
    {
        var digest = SessionTokenProtector.Digest(accessToken, true);
        if (digest is null || !Enum.IsDefined(audience)) return null;
        var row = await db.Set<Session>().AsNoTracking().SingleOrDefaultAsync(s => s.AccessTokenHash == digest
            && s.Audience == audience, ct);
        return row is not null && row.CanAccess(audience, clock.UtcNow) && await IsEligible(row.UserId, audience, ct)
            ? new(row.UserId, audience) : null;
    }

    public async Task RevokeAsync(string refreshToken, AuthAudience audience, CancellationToken ct)
    {
        var digest = SessionTokenProtector.Digest(refreshToken, false);
        if (digest is null || !Enum.IsDefined(audience)) return;
        await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted, ct);
        var family = await db.Set<Session>().Where(s => s.TokenHash == digest && s.Audience == audience)
            .Select(s => s.FamilyId).SingleOrDefaultAsync(ct);
        if (!family.HasValue) return;
        await LockFamily(family.Value, ct);
        await RevokeFamily(family.Value, clock.UtcNow, ct);
        await transaction.CommitAsync(ct);
    }

    private async Task RevokeFamily(Guid family, DateTimeOffset now, CancellationToken ct)
    {
        await db.Set<Session>().Where(s => s.FamilyId == family && s.RevokedAt == null)
            .ExecuteUpdateAsync(set => set.SetProperty(s => s.RevokedAt, now), ct);
    }
}
