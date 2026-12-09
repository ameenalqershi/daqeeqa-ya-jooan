using System.Globalization;
using Daqeeqa.Application.Identity;
using Daqeeqa.Domain.Identity;
using Daqeeqa.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Daqeeqa.Infrastructure.Identity;

public sealed class PostgresCustomerDirectorySearch(DaqeeqaDbContext db,IStaffPermissionService permissions):ICustomerDirectorySearch
{
    internal IQueryable<User> Query(string term,int offset,int pageSize)
    {
        var pattern=CustomerDirectorySearchRules.LiteralPattern(term);
        var customers=from membership in db.Set<UserRole>().AsNoTracking()
                      join role in db.Set<Role>().AsNoTracking() on membership.RoleId equals role.Id
                      where role.Code=="customer"
                      select membership.UserId;
        return db.Set<User>().AsNoTracking()
            .Where(u=>customers.Contains(u.Id)&&EF.Functions.ILike(u.Name,pattern,"\\"))
            .OrderBy(u=>u.Name).ThenBy(u=>u.Id).Skip(offset).Take(pageSize+1);
    }

    public async Task<CustomerDirectorySearchResult> SearchAsync(Guid actorId,string? search,int offset,int pageSize,CancellationToken ct)
    {
        if(actorId==Guid.Empty||!CustomerDirectorySearchRules.TryNormalize(search,out var term)
            ||offset is <0 or >100000||pageSize is <1 or >100)return new(AccountOutcome.Invalid);
        await using var tx=await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.RepeatableRead,ct);
        if(!await permissions.AllowsAsync(actorId,StaffPermission.ReadCustomers,ct))return new(AccountOutcome.Forbidden);
        var rows=await Query(term,offset,pageSize).Select(u=>new {u.Id,u.Name,u.Phone,u.Status,u.Version}).ToListAsync(ct);
        var page=new AccountPage(rows.Take(pageSize).Select(u=>new AccountSummary(u.Id,u.Name,ProfileRules.MaskPhone(u.Phone),u.Status,
            Convert.ToBase64String(System.Text.Encoding.ASCII.GetBytes(u.Version.ToString(CultureInfo.InvariantCulture))))).ToArray(),offset,rows.Count>pageSize);
        await tx.CommitAsync(ct);
        return new(AccountOutcome.Success,page);
    }
}
