using System.Globalization;
using Daqeeqa.Application.Identity;
using Daqeeqa.Application.Time;
using Daqeeqa.Domain.Identity;
using Daqeeqa.Domain.Operations;
using Daqeeqa.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace Daqeeqa.Infrastructure.Identity;

public sealed class PostgresCourierReview(DaqeeqaDbContext db,IClock clock,IStaffPermissionService permissions,IConfiguration configuration) : ICourierReview
{
    private static string Version(User u)=>Convert.ToBase64String(System.Text.Encoding.ASCII.GetBytes(u.Version.ToString(CultureInfo.InvariantCulture)));
    private static CourierReview View(User u,CourierProfile p)=>new(u.Id,u.Name,p.VehicleType,p.MaskedIdentityNumber??"",p.Status,u.Status,Version(u));
    private async Task<(User User,CourierProfile Profile)?> Find(Guid id,CancellationToken ct)
    {
        var row=await (from u in db.Set<User>() join p in db.Set<CourierProfile>() on u.Id equals p.UserId
                      where u.Id==id && (from m in db.Set<UserRole>() join r in db.Set<Role>() on m.RoleId equals r.Id where m.UserId==id && r.Code=="courier" select m.Id).Any() select new{u,p}).SingleOrDefaultAsync(ct);
        return row is null?null:(row.u,row.p);
    }
    public async Task<CourierReviewResult> GetAsync(Guid actorId,Guid userId,CancellationToken ct)
    {
        if(!await permissions.AllowsAsync(actorId,StaffPermission.ReadCouriers,ct))return new(AccountOutcome.Forbidden);
        var row=await Find(userId,ct);
        return row is null?new(AccountOutcome.NotFound):new(AccountOutcome.Success,View(row.Value.User,row.Value.Profile));
    }
    public async Task<CourierReviewResult> ReviewAsync(Guid actorId,Guid userId,string decision,string? identityNumber,string version,string correlationId,CancellationToken ct)
    {
        if(actorId==Guid.Empty||userId==Guid.Empty||decision is not ("Approved" or "Rejected")||
            (decision=="Approved"?!StaffProvisioningRules.IsValidIdentityNumber(identityNumber):identityNumber is not null)
            ||string.IsNullOrWhiteSpace(version)||string.IsNullOrWhiteSpace(correlationId)||correlationId.Length>128)return new(AccountOutcome.Invalid);
        await using var tx=await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted,ct);
        await IdentityWriteLocks.Administration(db,ct);
        if(!await permissions.AllowsAsync(actorId,StaffPermission.ReviewCourierIdentity,ct))return new(AccountOutcome.Forbidden);
        var phone=await db.Set<User>().Where(u=>u.Id==userId).Select(u=>u.Phone).SingleOrDefaultAsync(ct);
        if(phone is null)return new(AccountOutcome.NotFound);
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({phone}, 0))",ct);
        await IdentityWriteLocks.User(db,userId,ct);
        var row=await Find(userId,ct);
        if(row is null)return new(AccountOutcome.NotFound);
        var (user,profile)=row.Value;
        if(Version(user)!=version)return new(AccountOutcome.Conflict);
        // Approval is an administrator's explicit attestation after examining the actual document offline.
        if(!CourierReviewPolicy.CanDecide(user.Status,profile.Status,user.StaffPasswordHash is not null))return new(AccountOutcome.Invalid);
        if(decision=="Approved")
        {
            if(profile.ProtectedIdentityNumber is null)return new(AccountOutcome.Invalid);
            var matches=CourierIdentityProtector.Matches(configuration,profile.ProtectedIdentityNumber,identityNumber!,user.Id);
            if(matches is null)return new(AccountOutcome.Unavailable);
            if(matches!=true)return new(AccountOutcome.Invalid);
        }
        profile.Status=decision;
        db.Entry(user).Property(u=>u.Status).IsModified=true;
        db.Add(new AuditEntry{ActorId=actorId,TargetId=userId,TargetType="CourierProfile",Action=decision=="Approved"?"courier.identity.approved":"courier.identity.rejected",CorrelationId=correlationId,OccurredAt=clock.UtcNow});
        try{await db.SaveChangesAsync(ct);}catch(DbUpdateConcurrencyException){return new(AccountOutcome.Conflict);}
        await tx.CommitAsync(ct);
        return new(AccountOutcome.Success,View(user,profile));
    }
    public async Task<CourierReviewResult> ReopenAsync(Guid actorId,Guid userId,string version,string correlationId,CancellationToken ct)
    {
        if(actorId==Guid.Empty||userId==Guid.Empty||string.IsNullOrWhiteSpace(version)
            ||string.IsNullOrWhiteSpace(correlationId)||correlationId.Length>128)return new(AccountOutcome.Invalid);
        await using var tx=await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted,ct);
        await IdentityWriteLocks.Administration(db,ct);
        if(!await permissions.AllowsAsync(actorId,StaffPermission.ReviewCourierIdentity,ct))return new(AccountOutcome.Forbidden);
        var phone=await db.Set<User>().Where(u=>u.Id==userId).Select(u=>u.Phone).SingleOrDefaultAsync(ct);
        if(phone is null)return new(AccountOutcome.NotFound);
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({phone}, 0))",ct);
        await IdentityWriteLocks.User(db,userId,ct);
        var row=await Find(userId,ct);
        if(row is null)return new(AccountOutcome.NotFound);
        var (user,profile)=row.Value;
        if(Version(user)!=version)return new(AccountOutcome.Conflict);
        if(!CourierReviewPolicy.CanReopen(user.Status,profile.Status,user.StaffPasswordHash is not null)
            ||profile.ProtectedIdentityNumber is null)return new(AccountOutcome.Invalid);
        profile.Status="Pending";
        db.Entry(user).Property(u=>u.Status).IsModified=true;
        db.Add(new AuditEntry{ActorId=actorId,TargetId=userId,TargetType="CourierProfile",Action="courier.identity.reopened",
            CorrelationId=correlationId,OccurredAt=clock.UtcNow});
        try{await db.SaveChangesAsync(ct);}catch(DbUpdateConcurrencyException){return new(AccountOutcome.Conflict);}
        await tx.CommitAsync(ct);
        return new(AccountOutcome.Success,View(user,profile));
    }
}
