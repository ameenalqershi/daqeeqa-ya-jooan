using System.Globalization;
using Daqeeqa.Application.Identity;
using Daqeeqa.Application.Time;
using Daqeeqa.Domain.Identity;
using Daqeeqa.Domain.Operations;
using Daqeeqa.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Daqeeqa.Infrastructure.Identity;

public sealed class PostgresStaffProvisioning(DaqeeqaDbContext db,IClock clock,IStaffPermissionService permissions) : IStaffProvisioning
{
    private static string Version(User u) => Convert.ToBase64String(System.Text.Encoding.ASCII.GetBytes(u.Version.ToString(CultureInfo.InvariantCulture)));
    private static ProvisionedAccount View(User u,string role) => new(u.Id,u.Name,ProfileRules.MaskPhone(u.Phone),u.Status,role,Version(u));
    private static bool ValidCorrelation(string correlation) => !string.IsNullOrWhiteSpace(correlation) && correlation.Length<=128;
    private IQueryable<Guid> UsersWithRole(string code) =>
        from m in db.Set<UserRole>() join r in db.Set<Role>() on m.RoleId equals r.Id where r.Code==code select m.UserId;
    private async Task<Role> EnsureRole(string code,CancellationToken ct)
    {
        var role=await db.Set<Role>().SingleOrDefaultAsync(r=>r.Code==code,ct);
        if(role is not null) return role;
        role=new Role {Code=code,Name=code}; db.Add(role); return role;
    }
    private void Audit(Guid actor,Guid target,string action,string correlation,DateTimeOffset now)
        => db.Add(new AuditEntry {ActorId=actor,TargetId=target,TargetType="User",Action=action,CorrelationId=correlation,OccurredAt=now});
    public async Task<ProvisioningResult> CreateAsync(Guid actor,string? phone,string? name,string? email,string? password,
        string? role,string? vehicle,string correlationId,CancellationToken ct)
    {
        var courier=role=="courier";
        if ((!courier && !StaffProvisioningRules.IsStaffRole(role)) ||
            (courier ? !StaffProvisioningRules.ValidVehicle(vehicle) : vehicle is not null)
            || !YemenPhone.TryNormalize(phone,out var normalizedPhone)
            || !ProfileRules.TryNormalize(name,email,out var normalizedName,out var normalizedEmail)
            || password is not {Length:>=12 and <=128} || !ValidCorrelation(correlationId))
            return new(AccountOutcome.Invalid);
        await using var tx=await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted,ct);
        await IdentityWriteLocks.Administration(db,ct);
        if(!await permissions.AllowsAsync(actor,StaffPermission.ManageStaff,ct)) return new(AccountOutcome.Forbidden);
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({normalizedPhone}, 0))",ct);
        if(await db.Set<User>().AnyAsync(u=>u.Phone==normalizedPhone,ct)) return new(AccountOutcome.Conflict);
        if(normalizedEmail is not null)
        {
            var lower=normalizedEmail.ToLowerInvariant();
            var staff=UsersWithRole("admin");
            if(await db.Set<User>().AnyAsync(u=>staff.Contains(u.Id)&&u.Email!=null&&u.Email.ToLower()==lower,ct))
                return new(AccountOutcome.Conflict);
        }
        var now=clock.UtcNow;
        var user=new User {Phone=normalizedPhone,Name=normalizedName,Email=normalizedEmail,
            Status=courier?"Pending":"Active",CreatedAt=now};
        user.SetStaffPasswordHash(StaffPasswordProtector.Hash(password));
        db.Add(user);
        var codes=courier?new[]{"courier"}:new[]{"admin",role!};
        foreach(var code in codes)
        {
            var assigned=await EnsureRole(code,ct);
            db.Add(new UserRole {UserId=user.Id,RoleId=assigned.Id,AssignedAt=now});
        }
        if(courier) db.Add(new CourierProfile {UserId=user.Id,VehicleType=vehicle!.Trim(),Status="Pending",CreatedAt=now});
        Audit(actor,user.Id,courier?"courier.provisioned":"staff.provisioned",correlationId,now);
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
        return new(AccountOutcome.Success,View(user,role!));
    }

    public async Task<ProvisioningResult> ChangeRoleAsync(Guid actor,Guid target,string? role,string version,string correlationId,CancellationToken ct)
    {
        if(!StaffProvisioningRules.IsStaffRole(role)||string.IsNullOrWhiteSpace(version)||!ValidCorrelation(correlationId))
            return new(AccountOutcome.Invalid);
        await using var tx=await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted,ct);
        await IdentityWriteLocks.Administration(db,ct);
        if(!await permissions.AllowsAsync(actor,StaffPermission.ManageStaff,ct)) return new(AccountOutcome.Forbidden);
        var phone=await db.Set<User>().Where(u=>u.Id==target).Select(u=>u.Phone).SingleOrDefaultAsync(ct);
        if(phone is null) return new(AccountOutcome.NotFound);
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({phone}, 0))",ct);
        await IdentityWriteLocks.User(db,target,ct);
        var user=await db.Set<User>().SingleOrDefaultAsync(u=>u.Id==target,ct);
        if(user is null || !await UsersWithRole("admin").ContainsAsync(target,ct)) return new(AccountOutcome.NotFound);
        if(Version(user)!=version) return new(AccountOutcome.Conflict);
        var old=await (from m in db.Set<UserRole>() join r in db.Set<Role>() on m.RoleId equals r.Id
            where m.UserId==target && (r.Code=="administrator"||r.Code=="supervisor"||r.Code=="accountant")
            select new {Membership=m,Code=r.Code}).ToListAsync(ct);
        if(old.Count==1&&old[0].Code==role) { await tx.CommitAsync(ct); return new(AccountOutcome.Success,View(user,role!)); }
        if(user.Status=="Active"&&old.Any(x=>x.Code=="administrator")&&role!="administrator")
        {
            var admins=UsersWithRole("admin"); var owners=UsersWithRole("administrator");
            var count=await db.Set<User>().CountAsync(u=>u.Status=="Active"&&admins.Contains(u.Id)&&owners.Contains(u.Id),ct);
            if(!StaffAccessPolicy.CanRemoveAdministrator(true,count)) return new(AccountOutcome.LastAdministrator);
        }
        db.RemoveRange(old.Where(x=>x.Code!=role).Select(x=>x.Membership));
        if (!old.Any(x=>x.Code==role))
        {
            var assigned=await EnsureRole(role!,ct);
            db.Add(new UserRole {UserId=target,RoleId=assigned.Id,AssignedAt=clock.UtcNow});
        }
        // Force xmin to advance on a membership-only update so stale role edits fail.
        db.Entry(user).Property(x=>x.Name).IsModified=true;
        var now=clock.UtcNow;
        await db.Set<Session>().Where(s=>s.UserId==target&&s.RevokedAt==null)
            .ExecuteUpdateAsync(set=>set.SetProperty(s=>s.RevokedAt,now),ct);
        await db.Set<OtpChallenge>().Where(c=>c.Phone==phone&&c.ConsumedAt==null)
            .ExecuteUpdateAsync(set=>set.SetProperty(c=>c.ConsumedAt,now),ct);
        Audit(actor,target,"staff.role."+role,correlationId,now);
        try { await db.SaveChangesAsync(ct); } catch(DbUpdateConcurrencyException) { return new(AccountOutcome.Conflict); }
        await tx.CommitAsync(ct); return new(AccountOutcome.Success,View(user,role!));
    }
}
