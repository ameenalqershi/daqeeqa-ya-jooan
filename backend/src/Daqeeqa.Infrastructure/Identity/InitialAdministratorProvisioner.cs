using Daqeeqa.Application.Time;
using Daqeeqa.Domain.Identity;
using Daqeeqa.Domain.Operations;
using Daqeeqa.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace Daqeeqa.Infrastructure.Identity;

// Operational one-shot service, deliberately not registered as an HTTP handler.
public sealed class InitialAdministratorProvisioner(DaqeeqaDbContext db,IClock clock,IConfiguration config)
{
    public async Task<bool> RunAsync(CancellationToken ct)
    {
        if(!string.Equals(config["Identity:Bootstrap:Enabled"],"true",StringComparison.OrdinalIgnoreCase)
           ||!YemenPhone.TryNormalize(config["Identity:Bootstrap:Phone"],out var phone)
           ||!ProfileRules.TryNormalize(config["Identity:Bootstrap:Name"],config["Identity:Bootstrap:Email"],out var name,out var email)
           ||!StaffProvisioningRules.IsValidPassword(config["Identity:Bootstrap:Password"]))
            return false;

        await using var tx=await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted,ct);
        await IdentityWriteLocks.Administration(db,ct);
        // Existing administration memberships, even blocked ones, prevent bootstrap.
        // Recovery is an independently authorized operation, not bootstrap.
        if(await (from m in db.Set<UserRole>() join r in db.Set<Role>() on m.RoleId equals r.Id
                  where r.Code=="admin"||r.Code==StaffAccessPolicy.Administrator select m.Id).AnyAsync(ct))return false;
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({phone}, 0))",ct);
        if(await db.Set<User>().AnyAsync(u=>u.Phone==phone,ct))return false;
        var now=clock.UtcNow;
        var user=new User{Phone=phone,Name=name,Email=email,Status="Active",CreatedAt=now};
        user.SetStaffPasswordHash(StaffPasswordProtector.Hash(config["Identity:Bootstrap:Password"]!));
        db.Add(user);
        foreach(var code in new[]{"admin",StaffAccessPolicy.Administrator})
        {
            var role=await db.Set<Role>().SingleOrDefaultAsync(r=>r.Code==code,ct);
            if(role is null){role=new Role{Code=code,Name=code};db.Add(role);}
            db.Add(new UserRole{UserId=user.Id,RoleId=role.Id,AssignedAt=now});
        }
        db.Add(new AuditEntry{ActorId=null,TargetId=user.Id,TargetType="User",Action="administrator.bootstrap",
            CorrelationId=Guid.NewGuid().ToString("N"),OccurredAt=now});
        await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
        return true;
    }
}
