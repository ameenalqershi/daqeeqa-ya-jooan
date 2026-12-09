using Daqeeqa.Application.Identity;
using Daqeeqa.Application.Time;
using Daqeeqa.Domain.Identity;
using Daqeeqa.Domain.Operations;
using Daqeeqa.Infrastructure.Identity;
using Daqeeqa.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Daqeeqa.FoundationTests;
[Trait("Category","PostgresOtp")]
[Collection("PostgreSQL authentication database")]
public sealed class PostgresProfileTests
{
    private sealed class Clock : IClock { public DateTimeOffset UtcNow => DateTimeOffset.UtcNow; }
    private static DaqeeqaDbContext Db() => new(new DbContextOptionsBuilder<DaqeeqaDbContext>()
        .UseNpgsql(Environment.GetEnvironmentVariable("DAQEEQA_OTP_TEST_DB") ?? throw new InvalidOperationException("Disposable database required.")).Options);

    [Fact]
    public async Task ProfileUpdateIsOwnedVersionedAndAudited()
    {
        Guid id;
        await using (var db = Db())
        {
            await db.Database.MigrateAsync();
            var role = await db.Set<Role>().SingleAsync(r=>r.Code=="customer");
            var user = new User { Phone="+9677"+System.Security.Cryptography.RandomNumberGenerator.GetInt32(100000000).ToString("D8",System.Globalization.CultureInfo.InvariantCulture),
                Name="Synthetic",Status="Active",CreatedAt=DateTimeOffset.UtcNow };
            db.Add(user); db.Add(new UserRole { UserId=user.Id,RoleId=role.Id,AssignedAt=DateTimeOffset.UtcNow });
            await db.SaveChangesAsync(); id=user.Id;
        }
        var principal=new SessionPrincipal(id,AuthAudience.Customer);
        OwnProfile current;
        await using(var db=Db())
        {
            var service=new PostgresProfileService(db,new Clock());
            current=Assert.IsType<OwnProfile>(await service.GetAsync(principal,default));
            Assert.Null(await service.GetAsync(new(id,AuthAudience.Admin),default));
        }
        var correlation=Guid.NewGuid().ToString();
        await using(var db=Db())
        {
            var result=await new PostgresProfileService(db,new Clock()).UpdateAsync(principal," Updated ","profile@example.invalid",current.Version,correlation,default);
            Assert.Equal(ProfileOutcome.Updated,result.Outcome);
            Assert.Equal("Updated",result.Profile!.Name);
            Assert.NotEqual(current.Version,result.Profile.Version);
            Assert.Equal(current.Phone,result.Profile.Phone);
        }
        await using(var db=Db())
        {
            var result=await new PostgresProfileService(db,new Clock()).UpdateAsync(principal,"Stale",null,current.Version,Guid.NewGuid().ToString(),default);
            Assert.Equal(ProfileOutcome.Conflict,result.Outcome);
            var audit=await db.Set<AuditEntry>().SingleAsync(a=>a.CorrelationId==correlation);
            Assert.Equal(id,audit.ActorId);
            Assert.Equal(id,audit.TargetId);
            Assert.Equal("profile.updated",audit.Action);
            Assert.Equal("Updated",(await db.Set<User>().SingleAsync(u=>u.Id==id)).Name);
        }
    }
    [Theory]
    [InlineData("admin")]
    [InlineData("courier")]
    public async Task SharedStaffIdentityCannotChangeSignInEmailThroughCustomerProfile(string staffRole)
    {
        Guid id;
        const string original="shared-profile@example.invalid";
        await using(var db=Db())
        {
            await db.Database.MigrateAsync();
            var user=new User{Phone="+9677"+System.Security.Cryptography.RandomNumberGenerator.GetInt32(100000000).ToString("D8"),
                Name="Synthetic shared profile",Email=original,Status="Active",CreatedAt=DateTimeOffset.UtcNow};
            db.Add(user);
            foreach(var code in new[]{"customer",staffRole})
            {
                var role=await db.Set<Role>().SingleOrDefaultAsync(r=>r.Code==code);
                if(role is null){role=new Role{Code=code,Name=code};db.Add(role);}
                db.Add(new UserRole{UserId=user.Id,RoleId=role.Id,AssignedAt=DateTimeOffset.UtcNow});
            }
            await db.SaveChangesAsync();id=user.Id;
        }
        var principal=new SessionPrincipal(id,AuthAudience.Customer);
        await using(var db=Db())
        {
            var service=new PostgresProfileService(db,new Clock());
            var profile=Assert.IsType<OwnProfile>(await service.GetAsync(principal,default));
            var forbidden=await service.UpdateAsync(principal,"Changed","different@example.invalid",profile.Version,"shared-email-denied",default);
            Assert.Equal(ProfileOutcome.Forbidden,forbidden.Outcome);
            var allowed=await service.UpdateAsync(principal,"Updated synthetic",original,profile.Version,"shared-name-allowed",default);
            Assert.Equal(ProfileOutcome.Updated,allowed.Outcome);
        }
        await using(var db=Db())
        {
            var user=await db.Set<User>().SingleAsync(u=>u.Id==id);
            Assert.Equal(original,user.Email);
            Assert.Equal("Updated synthetic",user.Name);
            Assert.False(await db.Set<AuditEntry>().AnyAsync(a=>a.TargetId==id&&a.CorrelationId=="shared-email-denied"));
            Assert.Equal(1,await db.Set<AuditEntry>().CountAsync(a=>a.TargetId==id&&a.CorrelationId=="shared-name-allowed"));
        }
    }
}
