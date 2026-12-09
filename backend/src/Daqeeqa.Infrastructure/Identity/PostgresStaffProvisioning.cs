using System.Globalization;
using Daqeeqa.Application.Identity;
using Daqeeqa.Application.Time;
using Daqeeqa.Domain.Identity;
using Daqeeqa.Domain.Operations;
using Daqeeqa.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace Daqeeqa.Infrastructure.Identity;

public sealed class PostgresStaffProvisioning(DaqeeqaDbContext db,IClock clock,IStaffPermissionService permissions,IConfiguration configuration) : IStaffProvisioning
{
    private static string Version(uint version) => Convert.ToBase64String(System.Text.Encoding.ASCII.GetBytes(version.ToString(CultureInfo.InvariantCulture)));
    private static AccountSummary View(User user)=>new(user.Id,user.Name,ProfileRules.MaskPhone(user.Phone),user.Status,Version(user.Version));
    private IQueryable<Guid> WithRole(string code)=>from m in db.Set<UserRole>() join r in db.Set<Role>() on m.RoleId equals r.Id where r.Code==code select m.UserId;
    private async Task<Role> RoleAsync(string code,CancellationToken ct)
    {
        var role=await db.Set<Role>().SingleOrDefaultAsync(r=>r.Code==code,ct);
        if(role is not null)return role;
        role=new Role{Code=code,Name=code};
        db.Add(role);
        return role;
    }
    private static bool CorrelationValid(string? value)=>!string.IsNullOrWhiteSpace(value)&&value.Length<=128;
    private void Audit(Guid actor,Guid target,string action,string correlation,DateTimeOffset now)
        =>db.Add(new AuditEntry{ActorId=actor,TargetId=target,TargetType="User",Action=action,CorrelationId=correlation,OccurredAt=now});

    public async Task<AccountResult> CreateAsync(Guid actorId,ProvisionAccount input,string correlationId,CancellationToken ct)
    {
        if(actorId==Guid.Empty || !CorrelationValid(correlationId) || !StaffProvisioningRules.IsProvisionableRole(input.Role)
            || !YemenPhone.TryNormalize(input.Phone,out var phone)
            || !ProfileRules.TryNormalize(input.Name,input.Email,out var name,out var email)
            || (input.Role=="courier"?(!StaffProvisioningRules.IsValidVehicle(input.VehicleType)||!StaffProvisioningRules.IsValidIdentityNumber(input.IdentityNumber)||input.Password is not null)
                :input.VehicleType is not null||input.IdentityNumber is not null||!StaffProvisioningRules.IsValidPassword(input.Password)))
            return new(AccountOutcome.Invalid);
        var courier=input.Role=="courier";
        await using var tx=await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted,ct);
        await IdentityWriteLocks.Administration(db,ct);
        // Provisioning creates credentials; only an explicit administrator may perform it.
        if(!await permissions.AllowsAsync(actorId,StaffPermission.ManageStaff,ct))return new(AccountOutcome.Forbidden);
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({phone}, 0))",ct);
        if(await db.Set<User>().AnyAsync(u=>u.Phone==phone,ct))return new(AccountOutcome.Conflict);
        if(!courier && email is not null)
        {
            var normalized=email.ToLowerInvariant();
            if(await db.Set<User>().AnyAsync(u=>WithRole("admin").Contains(u.Id)&&u.Email!=null&&u.Email.ToLower()==normalized,ct))
                return new(AccountOutcome.Conflict);
        }
        var now=clock.UtcNow;
        var user=new User{Phone=phone,Name=name,Email=email,Status=courier?"Pending":"Active",CreatedAt=now};
        if(!courier)user.SetStaffPasswordHash(StaffPasswordProtector.Hash(input.Password!));
        db.Add(user);
        var audience=await RoleAsync(courier?"courier":"admin",ct);
        db.Add(new UserRole{UserId=user.Id,RoleId=audience.Id,AssignedAt=now});
        if(courier)
        {
            var identity=CourierIdentityProtector.Protect(configuration,input.IdentityNumber!,user.Id);
            if(identity is null)return new(AccountOutcome.Unavailable);
            db.Add(new CourierProfile{UserId=user.Id,VehicleType=input.VehicleType!.Trim(),Status="Pending",CreatedAt=now,
                ProtectedIdentityNumber=identity,MaskedIdentityNumber="****"+input.IdentityNumber![^2..]});
        }
        else
        {
            var role=await RoleAsync(input.Role,ct);
            db.Add(new UserRole{UserId=user.Id,RoleId=role.Id,AssignedAt=now});
        }
        Audit(actorId,user.Id,courier?"courier.provisioned":"staff.provisioned",correlationId,now);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return new(AccountOutcome.Success,View(user));
    }

    public async Task<AccountResult> ChangeRoleAsync(Guid actorId,Guid targetId,string role,string version,string correlationId,CancellationToken ct)
    {
        if(actorId==Guid.Empty||targetId==Guid.Empty||!StaffProvisioningRules.IsStaffRole(role)||string.IsNullOrWhiteSpace(version)||!CorrelationValid(correlationId))
            return new(AccountOutcome.Invalid);
        await using var tx=await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted,ct);
        await IdentityWriteLocks.Administration(db,ct);
        if(!await permissions.AllowsAsync(actorId,StaffPermission.ManageStaff,ct))return new(AccountOutcome.Forbidden);
        var phone=await db.Set<User>().Where(u=>u.Id==targetId&&WithRole("admin").Contains(u.Id)).Select(u=>u.Phone).SingleOrDefaultAsync(ct);
        if(phone is null)return new(AccountOutcome.NotFound);
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({phone}, 0))",ct);
        await IdentityWriteLocks.User(db,targetId,ct);
        var user=await db.Set<User>().SingleAsync(u=>u.Id==targetId,ct);
        if(Version(user.Version)!=version)return new(AccountOutcome.Conflict);
        var subroles=await (from m in db.Set<UserRole>() join r in db.Set<Role>() on m.RoleId equals r.Id
            where m.UserId==targetId&&(r.Code=="administrator"||r.Code=="supervisor"||r.Code=="accountant"||r.Code=="support") select new{Membership=m,r.Code}).ToListAsync(ct);
        if(subroles.Count==1&&subroles[0].Code==role){await tx.CommitAsync(ct);return new(AccountOutcome.Success,View(user));}
        if(role!="administrator"&&user.Status=="Active"&&subroles.Any(x=>x.Code=="administrator"))
        {
            var count=await db.Set<User>().CountAsync(u=>u.Status=="Active"&&WithRole("admin").Contains(u.Id)&&WithRole("administrator").Contains(u.Id),ct);
            if(!StaffAccessPolicy.CanRemoveAdministrator(true,count))return new(AccountOutcome.LastAdministrator);
        }
        var now=clock.UtcNow;
        var replacement=await RoleAsync(role,ct);
        db.RemoveRange(subroles.Where(x=>x.Code!=role).Select(x=>x.Membership));
        if(!subroles.Any(x=>x.Code==role))db.Add(new UserRole{UserId=targetId,RoleId=replacement.Id,AssignedAt=now});
        // Force row-version advancement even when profile fields are unchanged.
        db.Entry(user).Property(u=>u.Status).IsModified=true;
        await db.Set<Session>().Where(s=>s.UserId==targetId&&s.RevokedAt==null).ExecuteUpdateAsync(s=>s.SetProperty(x=>x.RevokedAt,now),ct);
        await db.Set<OtpChallenge>().Where(c=>c.Phone==phone&&c.ConsumedAt==null).ExecuteUpdateAsync(s=>s.SetProperty(x=>x.ConsumedAt,now),ct);
        Audit(actorId,targetId,"staff.role.changed",correlationId,now);
        try{await db.SaveChangesAsync(ct);}catch(DbUpdateConcurrencyException){return new(AccountOutcome.Conflict);}
        await tx.CommitAsync(ct);
        return new(AccountOutcome.Success,View(user));
    }
}
