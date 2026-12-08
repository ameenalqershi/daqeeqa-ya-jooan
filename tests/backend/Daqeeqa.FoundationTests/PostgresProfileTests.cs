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
}
