using System.Globalization;
using Daqeeqa.Application.Identity;
using Daqeeqa.Application.Time;
using Daqeeqa.Domain.Identity;
using Daqeeqa.Domain.Operations;
using Daqeeqa.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Daqeeqa.Infrastructure.Identity;

public sealed class PostgresProfileService(DaqeeqaDbContext db,IClock clock) : IProfileService
{
    private async Task<User?> Find(SessionPrincipal principal,CancellationToken ct)
    {
        if (!Enum.IsDefined(principal.Audience)) return null;
        var role = AudiencePolicy.RoleCode(principal.Audience);
        return await (from user in db.Set<User>()
                      join m in db.Set<UserRole>() on user.Id equals m.UserId
                      join r in db.Set<Role>() on m.RoleId equals r.Id
                      where user.Id == principal.UserId && user.Status == "Active" && r.Code == role
                      select user).SingleOrDefaultAsync(ct);
    }
    private static string Version(uint version) => Convert.ToBase64String(System.Text.Encoding.ASCII.GetBytes(version.ToString(CultureInfo.InvariantCulture)));
    private static OwnProfile View(User user,AuthAudience audience) => new(user.Id,user.Name,user.Phone,user.Email,
        AudiencePolicy.RoleCode(audience),Version(user.Version));

    public async Task<OwnProfile?> GetAsync(SessionPrincipal principal,CancellationToken ct)
        => await Find(principal,ct) is { } user ? View(user,principal.Audience) : null;

    public async Task<ProfileUpdateResult> UpdateAsync(SessionPrincipal principal,string? name,string? email,string version,string correlationId,CancellationToken ct)
    {
        // Staff email is a sign-in identifier. A separate verified credential-change workflow is required.
        if (principal.Audience != AuthAudience.Customer) return new(ProfileOutcome.Forbidden);
        if (!ProfileRules.TryNormalize(name,email,out _,out var normalizedEmail) || string.IsNullOrWhiteSpace(version)
            || string.IsNullOrWhiteSpace(correlationId) || correlationId.Length > 128) return new(ProfileOutcome.Invalid);
        // Serialize profile writes against administrative role/status changes and session operations.
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted,ct);
        await IdentityWriteLocks.User(db,principal.UserId,ct);
        var user = await Find(principal,ct);
        if (user is null) return new(ProfileOutcome.NotFound);
        await db.Entry(user).ReloadAsync(ct);
        if(user.Status!="Active")return new(ProfileOutcome.NotFound);
        if (Version(user.Version) != version) return new(ProfileOutcome.Conflict);
        // A shared user record can have both customer and staff memberships.
        // Customer-profile updates must never change a staff sign-in identifier.
        if(!string.Equals(user.Email,normalizedEmail,StringComparison.Ordinal))
        {
            var staffMembership=await (from m in db.Set<UserRole>() join r in db.Set<Role>() on m.RoleId equals r.Id
                where m.UserId==user.Id && (r.Code=="admin"||r.Code=="courier") select m.Id).AnyAsync(ct);
            if(user.StaffPasswordHash is not null||staffMembership)return new(ProfileOutcome.Forbidden);
        }
        if (!user.TryUpdateProfile(name,email)) return new(ProfileOutcome.Invalid);
        db.Add(new AuditEntry { ActorId = user.Id,TargetId = user.Id,TargetType = "User",Action = "profile.updated",
            CorrelationId = correlationId,OccurredAt = clock.UtcNow });
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException) { return new(ProfileOutcome.Conflict); }
        await tx.CommitAsync(ct);
        return new(ProfileOutcome.Updated,View(user,principal.Audience));
    }
}

public sealed class PostgresStaffPermissionService(DaqeeqaDbContext db) : IStaffPermissionService
{
    public async Task<bool> AllowsAsync(Guid actorId,StaffPermission permission,CancellationToken ct)
    {
        var roles = await (from user in db.Set<User>().AsNoTracking()
                           join m in db.Set<UserRole>() on user.Id equals m.UserId
                           join r in db.Set<Role>() on m.RoleId equals r.Id
                           where user.Id == actorId && user.Status == "Active"
                           select r.Code).ToListAsync(ct);
        return StaffAccessPolicy.Allows("Active",roles,permission);
    }
}
