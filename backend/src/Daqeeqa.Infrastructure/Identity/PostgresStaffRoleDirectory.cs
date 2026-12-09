using System.Globalization;
using Daqeeqa.Application.Identity;
using Daqeeqa.Domain.Identity;
using Daqeeqa.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Daqeeqa.Infrastructure.Identity;

public sealed class PostgresStaffRoleDirectory(DaqeeqaDbContext db,IStaffPermissionService permissions):IStaffRoleDirectory
{
    internal IQueryable<User> PageQuery(int offset,int pageSize)
    {
        var admins=from m in db.Set<UserRole>().AsNoTracking()
                   join r in db.Set<Role>().AsNoTracking() on m.RoleId equals r.Id
                   where r.Code=="admin" select m.UserId;
        return db.Set<User>().AsNoTracking().Where(u=>admins.Contains(u.Id))
            .OrderBy(u=>u.Id).Skip(offset).Take(pageSize+1);
    }

    public async Task<StaffRolePageResult> ListAsync(Guid actorId,int offset,int pageSize,CancellationToken ct)
    {
        if(actorId==Guid.Empty||offset is <0 or >100000||pageSize is <1 or >100)return new(AccountOutcome.Invalid);
        await using var tx=await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.RepeatableRead,ct);
        if(!await permissions.AllowsAsync(actorId,StaffPermission.ManageStaff,ct))return new(AccountOutcome.Forbidden);
        var rows=await PageQuery(offset,pageSize).Select(u=>new {u.Id,u.Name,u.Phone,u.Status,u.Version}).ToListAsync(ct);
        var pageRows=rows.Take(pageSize).ToArray();
        var ids=pageRows.Select(u=>u.Id).ToArray();
        var memberships=await (from m in db.Set<UserRole>().AsNoTracking()
            join r in db.Set<Role>().AsNoTracking() on m.RoleId equals r.Id
            where ids.Contains(m.UserId)&&(r.Code=="administrator"||r.Code=="supervisor"||r.Code=="accountant"||r.Code=="support")
            select new {m.UserId,r.Code}).ToListAsync(ct);
        var roles=memberships.ToLookup(x=>x.UserId,x=>x.Code);
        var items=pageRows.Select(u=>new AccountDirectoryDetail(u.Id,u.Name,ProfileRules.MaskPhone(u.Phone),u.Status,
            Convert.ToBase64String(System.Text.Encoding.ASCII.GetBytes(u.Version.ToString(CultureInfo.InvariantCulture))),
            roles[u.Id].Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray())).ToArray();
        await tx.CommitAsync(ct);
        return new(AccountOutcome.Success,new(items,offset,rows.Count>pageSize));
    }
}
