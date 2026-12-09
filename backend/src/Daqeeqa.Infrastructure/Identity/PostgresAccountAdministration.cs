using System.Globalization;
using Daqeeqa.Application.Identity;
using Daqeeqa.Application.Time;
using Daqeeqa.Domain.Identity;
using Daqeeqa.Domain.Operations;
using Daqeeqa.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Daqeeqa.Infrastructure.Identity;

public sealed class PostgresAccountAdministration(DaqeeqaDbContext db,IClock clock,IStaffPermissionService permissions) : IAccountAdministration, IPendingCourierRestoration
{
    private static string Version(uint version) =>
        Convert.ToBase64String(System.Text.Encoding.ASCII.GetBytes(version.ToString(CultureInfo.InvariantCulture)));
    private static AccountSummary View(User user) => new(user.Id,user.Name,ProfileRules.MaskPhone(user.Phone),user.Status,Version(user.Version));

    private IQueryable<Guid> UsersWithRole(string role) =>
        from m in db.Set<UserRole>() join r in db.Set<Role>() on m.RoleId equals r.Id
        where r.Code == role select m.UserId;

    public async Task<AccountPage?> ListAsync(Guid actorId,AccountGroup group,int offset,int pageSize,CancellationToken ct)
    {
        if (!Enum.IsDefined(group) || offset < 0 || offset > 100000 || pageSize is < 1 or > 100)
            throw new ArgumentOutOfRangeException(nameof(pageSize));
        var (role,permission) = group switch
        {
            AccountGroup.Staff => ("admin",StaffPermission.ManageStaff),
            AccountGroup.Customers => ("customer",StaffPermission.ReadCustomers),
            _ => ("courier",StaffPermission.ReadCouriers)
        };
        if (!await permissions.AllowsAsync(actorId,permission,ct)) return null;
        var ids = UsersWithRole(role);
        var users = await db.Set<User>().AsNoTracking().Where(u=>ids.Contains(u.Id))
            .OrderBy(u=>u.Id).Skip(offset).Take(pageSize+1).ToListAsync(ct);
        return new(users.Take(pageSize).Select(View).ToArray(),offset,users.Count>pageSize);
    }

    public Task<AccountResult> SetStatusAsync(Guid actorId,Guid targetId,string status,string version,string correlationId,CancellationToken ct)
        =>status is "Active" or "Blocked"? ChangeStatusAsync(actorId,targetId,status,version,correlationId,ct):Task.FromResult(new AccountResult(AccountOutcome.Invalid));
    public Task<AccountResult> RestorePendingAsync(Guid actorId,Guid targetId,string version,string correlationId,CancellationToken ct)
        =>ChangeStatusAsync(actorId,targetId,"Pending",version,correlationId,ct);

    private async Task<AccountResult> ChangeStatusAsync(Guid actorId,Guid targetId,string status,string version,string correlationId,CancellationToken ct)
    {
        if (actorId == Guid.Empty || targetId == Guid.Empty || status is not ("Active" or "Blocked" or "Pending") ||
            string.IsNullOrWhiteSpace(version) || string.IsNullOrWhiteSpace(correlationId) || correlationId.Length>128)
            return new(AccountOutcome.Invalid);
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted,ct);
        // All administrator-changing operations must take this same lock before checking authorization or counts.
        await IdentityWriteLocks.Administration(db,ct);
        if (!await permissions.AllowsAsync(actorId,StaffPermission.SuspendAccounts,ct))
            return new(AccountOutcome.Forbidden);
        var phone = await db.Set<User>().Where(u=>u.Id==targetId).Select(u=>u.Phone).SingleOrDefaultAsync(ct);
        if (phone is null) return new(AccountOutcome.NotFound);
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({phone}, 0))",ct);
        await IdentityWriteLocks.User(db,targetId,ct);
        var target=await db.Set<User>().SingleOrDefaultAsync(u=>u.Id==targetId,ct);
        if (target is null) return new(AccountOutcome.NotFound);
        await db.Entry(target).ReloadAsync(ct);
        if (Version(target.Version)!=version) return new(AccountOutcome.Conflict);
        if(status=="Pending")
        {
            var review=await db.Set<CourierProfile>().Where(c=>c.UserId==targetId).Select(c=>c.Status).SingleOrDefaultAsync(ct);
            var courierOnly=await UsersWithRole("courier").AnyAsync(id=>id==targetId,ct)
                && !await UsersWithRole("admin").AnyAsync(id=>id==targetId,ct)
                && !await UsersWithRole("customer").AnyAsync(id=>id==targetId,ct);
            if(!CourierReviewPolicy.CanRestorePending(target.Status,review,target.StaffPasswordHash is not null,courierOnly))
                return new(AccountOutcome.Invalid);
        }
        if(status=="Active" && await db.Set<CourierProfile>().AnyAsync(c=>c.UserId==targetId && (c.Status!="Approved" || target.StaffPasswordHash==null),ct))
            return new(AccountOutcome.Invalid);
        if (target.Status == status)
        {
            await tx.CommitAsync(ct);
            return new(AccountOutcome.Success,View(target));
        }
        if (status=="Blocked")
        {
            var administrators=UsersWithRole(StaffAccessPolicy.Administrator);
            var admins=UsersWithRole("admin");
            var activeAdmins=db.Set<User>().Where(u=>u.Status=="Active" && administrators.Contains(u.Id) && admins.Contains(u.Id));
            var isAdmin=await activeAdmins.AnyAsync(u=>u.Id==targetId,ct);
            var count=isAdmin ? await activeAdmins.CountAsync(ct) : 0;
            if (!StaffAccessPolicy.CanRemoveAdministrator(isAdmin,count)) return new(AccountOutcome.LastAdministrator);
        }
        target.Status=status;
        var now=clock.UtcNow;
        // Invalidate all audiences; restoration never re-enables old credentials.
        await db.Set<Session>().Where(s=>s.UserId==targetId && s.RevokedAt==null)
            .ExecuteUpdateAsync(set=>set.SetProperty(s=>s.RevokedAt,now),ct);
        await db.Set<OtpChallenge>().Where(c=>c.Phone==phone && c.ConsumedAt==null)
            .ExecuteUpdateAsync(set=>set.SetProperty(c=>c.ConsumedAt,now),ct);
        db.Add(new AuditEntry { ActorId=actorId,TargetId=targetId,TargetType="User",
            Action=status=="Blocked"?"account.blocked":status=="Pending"?"account.restored_pending":"account.restored",CorrelationId=correlationId,OccurredAt=now });
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException) { return new(AccountOutcome.Conflict); }
        await tx.CommitAsync(ct);
        return new(AccountOutcome.Success,View(target));
    }
}
