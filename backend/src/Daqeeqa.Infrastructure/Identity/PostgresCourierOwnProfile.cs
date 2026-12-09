using Daqeeqa.Application.Identity;
using Daqeeqa.Domain.Identity;
using Daqeeqa.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Daqeeqa.Infrastructure.Identity;
public sealed class PostgresCourierOwnProfile(DaqeeqaDbContext db):ICourierOwnProfile
{
    public async Task<CourierOwnProfile?> GetAsync(SessionPrincipal principal,CancellationToken ct)
    {
        if(principal.Audience!=AuthAudience.Courier)return null;
        var row=await (from p in db.Set<CourierProfile>().AsNoTracking()
                       join u in db.Set<User>() on p.UserId equals u.Id
                       join m in db.Set<UserRole>() on u.Id equals m.UserId
                       join r in db.Set<Role>() on m.RoleId equals r.Id
                       where u.Id==principal.UserId&&u.Status=="Active"&&r.Code=="courier"
                       select new{p.VehicleType,p.MaskedIdentityNumber,p.Status}).SingleOrDefaultAsync(ct);
        if(row is null)return null;
        return new(row.VehicleType,row.MaskedIdentityNumber is null?[]:[new("identity",row.MaskedIdentityNumber,row.Status)]);
    }
}
