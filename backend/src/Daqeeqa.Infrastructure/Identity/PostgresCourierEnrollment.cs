using Daqeeqa.Application.Identity;
using Daqeeqa.Application.Time;
using Daqeeqa.Domain.Identity;
using Daqeeqa.Domain.Operations;
using Daqeeqa.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Daqeeqa.Infrastructure.Identity;

public sealed class PostgresCourierEnrollment(DaqeeqaDbContext db,IClock clock,IOtpCodeProtector protector,
    IOtpChallengeStore challenges,IOtpDelivery delivery) : ICourierEnrollment
{
    private DateTimeOffset Now()
    {
        var utc=clock.UtcNow.ToUniversalTime();
        return utc.AddTicks(-(utc.Ticks%10));
    }
    private IQueryable<User> Eligible() =>
        from u in db.Set<User>()
        join p in db.Set<CourierProfile>() on u.Id equals p.UserId
        where u.Status=="Pending" && u.StaffPasswordHash==null && p.Status=="Approved"
            && p.ProtectedIdentityNumber!=null
            && (from m in db.Set<UserRole>() join r in db.Set<Role>() on m.RoleId equals r.Id
                where m.UserId==u.Id && r.Code=="courier" select m.Id).Any()
        select u;

    public async Task<AuthenticationResult<ChallengeResult>> RequestAsync(string phone,CancellationToken ct)
    {
        if(!YemenPhone.TryNormalize(phone,out var canonical))return AuthenticationResult<ChallengeResult>.Fail("invalid_phone");
        if(delivery is HttpOtpDelivery gateway && !gateway.IsConfigured)return AuthenticationResult<ChallengeResult>.Fail("otp_unavailable");
        var id=Guid.NewGuid();var now=Now();
        var response=new ChallengeResult(id,now.Add(OtpChallenge.Lifetime),(int)OtpChallenge.ResendCooldown.TotalSeconds);
        var user=await Eligible().AsNoTracking().SingleOrDefaultAsync(u=>u.Phone==canonical,ct);
        // A generic response avoids disclosing account existence or approval status.
        if(user is null)return AuthenticationResult<ChallengeResult>.Success(response);
        var code=protector.GenerateCode();
        var challenge=new OtpChallenge(id,canonical,AuthAudience.Courier,protector.Digest(id,canonical,AuthAudience.Courier,code),
            now,user.Id,null,isCourierEnrollment:true);
        if(await challenges.IssueAsync(challenge,ct)!=OtpIssueStatus.Issued)
            return AuthenticationResult<ChallengeResult>.Success(response);
        try{await delivery.SendAsync(canonical,AuthAudience.Courier,code,ct);}
        catch(OtpDeliveryUnavailableException){return AuthenticationResult<ChallengeResult>.Fail("otp_unavailable");}
        return AuthenticationResult<ChallengeResult>.Success(response);
    }

    public async Task<AuthenticationResult<CourierEnrollmentResult>> CompleteAsync(Guid challengeId,string code,string password,CancellationToken ct)
    {
        var fail=AuthenticationResult<CourierEnrollmentResult>.Fail("invalid_otp");
        if(challengeId==Guid.Empty||!StaffProvisioningRules.IsValidPassword(password))return AuthenticationResult<CourierEnrollmentResult>.Fail("invalid_registration");
        var phone=await db.Set<OtpChallenge>().Where(c=>c.Id==challengeId&&c.IsCourierEnrollment).Select(c=>c.Phone).SingleOrDefaultAsync(ct);
        if(phone is null)return fail;
        await using var tx=await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted,ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({phone}, 0))",ct);
        var challenge=await db.Set<OtpChallenge>().SingleOrDefaultAsync(c=>c.Id==challengeId&&c.IsCourierEnrollment&&c.Audience==AuthAudience.Courier,ct);
        if(challenge?.StaffUserId is not Guid owner)return fail;
        await db.Entry(challenge).ReloadAsync(ct);
        await IdentityWriteLocks.User(db,owner,ct);
        var user=await Eligible().SingleOrDefaultAsync(u=>u.Id==owner&&u.Phone==phone,ct);
        if(user is null)return fail;
        await db.Entry(user).ReloadAsync(ct);
        if(user.Status!="Pending"||user.StaffPasswordHash is not null)return fail;
        var now=Now();
        if(challenge.Verify(protector.Matches(challenge,code),now)!=OtpOutcome.Verified)
        {
            await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return fail;
        }
        user.SetStaffPasswordHash(StaffPasswordProtector.Hash(password));
        user.Status="Active";
        await db.Set<OtpChallenge>().Where(c=>c.Phone==phone&&c.Id!=challengeId&&c.ConsumedAt==null)
            .ExecuteUpdateAsync(s=>s.SetProperty(c=>c.ConsumedAt,now),ct);
        db.Add(new AuditEntry{ActorId=owner,TargetId=owner,TargetType="User",Action="courier.enrolled",
            CorrelationId=challengeId.ToString("N"),OccurredAt=now});
        await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
        // Enrollment never issues a login session; normal staff password + MFA still applies.
        return AuthenticationResult<CourierEnrollmentResult>.Success(new(true));
    }
}
