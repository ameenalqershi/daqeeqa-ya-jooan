using Daqeeqa.Application.Identity;
using Daqeeqa.Domain.Identity;
using Daqeeqa.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Daqeeqa.Infrastructure.Identity;

public sealed class PostgresOtpChallengeStore(DaqeeqaDbContext db, IOtpCodeProtector protector) : IOtpChallengeStore
{
    private const int MaxIssuesPerWindow = 5;
    private static readonly TimeSpan Window = TimeSpan.FromMinutes(15);

    // A transaction-scoped PostgreSQL advisory lock serializes all challenge operations for one phone,
    // including an initial request when there is no row to lock. Hash collisions only serialize unrelated phones.
    private Task LockPhone(string phone, CancellationToken ct) =>
        db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({phone}, 0))", ct);

    public async Task<OtpIssueStatus> IssueAsync(OtpChallenge challenge, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted, cancellationToken);
        await LockPhone(challenge.Phone, cancellationToken);
        var rows = db.Set<OtpChallenge>();
        var recent = await rows.Where(c => c.Phone == challenge.Phone && c.CreatedAt > challenge.CreatedAt.Subtract(Window))
            .OrderByDescending(c => c.CreatedAt).Take(MaxIssuesPerWindow).ToListAsync(cancellationToken);
        if (recent.Count >= MaxIssuesPerWindow || recent.Any(c => !c.CanResend(challenge.CreatedAt)))
            return OtpIssueStatus.RateLimited;

        var prior = await rows.Where(c => c.Phone == challenge.Phone && c.Audience == challenge.Audience
            && c.ConsumedAt == null && c.ExpiresAt > challenge.CreatedAt).ToListAsync(cancellationToken);
        foreach (var c in prior) c.Invalidate(challenge.CreatedAt);
        rows.Add(challenge);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return OtpIssueStatus.Issued;
    }

    public async Task<OtpOutcome> VerifyAsync(Guid id, string phone, AuthAudience audience, string code,
        DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (!YemenPhone.IsCanonical(phone) || !Enum.IsDefined(audience) || id == Guid.Empty)
            return OtpOutcome.Invalid;
        await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted, cancellationToken);
        await LockPhone(phone, cancellationToken);
        var challenge = await db.Set<OtpChallenge>().SingleOrDefaultAsync(c => c.Id == id
            && c.Phone == phone && c.Audience == audience && !c.IsCourierEnrollment, cancellationToken);
        if (challenge is null) return OtpOutcome.Invalid;
        // Refresh tracked state after acquiring the lock in case the caller reused a context.
        await db.Entry(challenge).ReloadAsync(cancellationToken);
        var result = challenge.Verify(protector.Matches(challenge, code), now);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return result;
    }
}
