using System.Globalization;
using Daqeeqa.Application.Identity;
using Daqeeqa.Domain.Identity;
using Daqeeqa.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Daqeeqa.Infrastructure.Identity;

public sealed class PostgresAccountDirectoryDetails(DaqeeqaDbContext db,IStaffPermissionService permissions):IAccountDirectoryDetails
{
    public async Task<AccountDirectoryResult> GetAsync(Guid actorId,Guid targetId,AccountGroup group,CancellationToken ct)
    {
        if(actorId==Guid.Empty||targetId==Guid.Empty||group is not (AccountGroup.Staff or AccountGroup.Customers))
            return new(AccountOutcome.Invalid);
        var (audience,permission)=group==AccountGroup.Staff?("admin",StaffPermission.ManageStaff):("customer",StaffPermission.ReadCustomers);
        await using var tx=await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.RepeatableRead,ct);
        if(!await permissions.AllowsAsync(actorId,permission,ct))return new(AccountOutcome.Forbidden);
        var query=from m in db.Set<UserRole>().AsNoTracking()
                  join r in db.Set<Role>().AsNoTracking() on m.RoleId equals r.Id
                  where m.UserId==targetId select r.Code;
        var user=await db.Set<User>().AsNoTracking().SingleOrDefaultAsync(u=>u.Id==targetId&&query.Contains(audience),ct);
        if(user is null)return new(AccountOutcome.NotFound);
        var roles=group==AccountGroup.Staff
            ? (await query.ToArrayAsync(ct)).Where(StaffProvisioningRules.IsStaffRole).Order(StringComparer.Ordinal).ToArray()
            : new[]{"customer"};
        await tx.CommitAsync(ct);
        return new(AccountOutcome.Success,new(user.Id,user.Name,ProfileRules.MaskPhone(user.Phone),user.Status,
            Convert.ToBase64String(System.Text.Encoding.ASCII.GetBytes(user.Version.ToString(CultureInfo.InvariantCulture))),roles));
    }
}
