using Daqeeqa.Application.Identity;
using Daqeeqa.Domain.Identity;
using Daqeeqa.Infrastructure.Identity;
using Daqeeqa.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Daqeeqa.FoundationTests;
[Trait("Category","PostgresOtp")]
[Collection("PostgreSQL authentication database")]
public sealed class PostgresUserPreferenceTests
{
    private static DaqeeqaDbContext Db()=>new(new DbContextOptionsBuilder<DaqeeqaDbContext>()
        .UseNpgsql(Environment.GetEnvironmentVariable("DAQEEQA_OTP_TEST_DB")??throw new InvalidOperationException("Disposable test database required.")).Options);

    [Fact]
    public async Task PreferencesPersistPerOwnerAndAudienceWithOneConcurrentWinner()
    {
        Guid id;
        await using(var db=Db())
        {
            await db.Database.MigrateAsync();
            var user=new User{Phone="+9677"+System.Security.Cryptography.RandomNumberGenerator.GetInt32(100000000).ToString("D8"),
                Name="Synthetic preferences",Status="Active",CreatedAt=DateTimeOffset.UtcNow};
            db.Add(user);
            var customer=await db.Set<Role>().SingleAsync(r=>r.Code=="customer");
            var courier=await db.Set<Role>().SingleOrDefaultAsync(r=>r.Code=="courier");
            if(courier is null){courier=new Role{Code="courier",Name="Courier"};db.Add(courier);}
            foreach(var role in new[]{customer,courier})
                db.Add(new UserRole{UserId=user.Id,RoleId=role.Id,AssignedAt=DateTimeOffset.UtcNow});
            db.Add(new CourierProfile{UserId=user.Id,VehicleType="motorcycle",Status="Approved",CreatedAt=DateTimeOffset.UtcNow,
                ProtectedIdentityNumber="synthetic-ciphertext",MaskedIdentityNumber="****23"});
            await db.SaveChangesAsync();id=user.Id;
        }
        var customerPrincipal=new SessionPrincipal(id,AuthAudience.Customer);
        var courierPrincipal=new SessionPrincipal(id,AuthAudience.Courier);
        await using(var db=Db())
        {
            var service=new PostgresUserPreferences(db);
            Assert.Equal("initial",(await service.GetAsync(customerPrincipal,default)).Preferences!.Version);
            Assert.Null((await service.GetAsync(customerPrincipal,default)).Preferences!.LocationEnabled);
            Assert.False((await service.GetAsync(courierPrincipal,default)).Preferences!.LocationEnabled);
            Assert.Equal(ProfileOutcome.Forbidden,(await service.GetAsync(new(Guid.NewGuid(),AuthAudience.Customer),default)).Outcome);
            Assert.Equal(ProfileOutcome.Forbidden,(await service.GetAsync(new(id,AuthAudience.Admin),default)).Outcome);
            Assert.Equal(ProfileOutcome.Invalid,(await service.UpdateAsync(customerPrincipal,"ar",false,true,true,"initial",default)).Outcome);
        }
        async Task<PreferencesResult> Write()
        {
            await using var db=Db();
            return await new PostgresUserPreferences(db).UpdateAsync(customerPrincipal,"ar",false,true,null,"initial",default);
        }
        var results=await Task.WhenAll(Write(),Write());
        Assert.Single(results,x=>x.Outcome==ProfileOutcome.Updated);
        Assert.Single(results,x=>x.Outcome==ProfileOutcome.Conflict);
        await using(var db=Db())
        {
            var service=new PostgresUserPreferences(db);
            var saved=(await service.GetAsync(customerPrincipal,default)).Preferences!;
            Assert.False(saved.NotificationsEnabled);Assert.True(saved.ReduceMotion);
            Assert.Equal("initial",(await service.GetAsync(courierPrincipal,default)).Preferences!.Version);
            Assert.Equal(ProfileOutcome.Updated,(await service.UpdateAsync(courierPrincipal,"ar",true,false,true,"initial",default)).Outcome);
            Assert.Equal(2,await db.Set<UserPreference>().CountAsync(p=>p.UserId==id));
            var courierProfile=await new PostgresCourierOwnProfile(db).GetAsync(courierPrincipal,default);
            Assert.Equal("****23",Assert.Single(courierProfile!.Documents).MaskedNumber);
            Assert.Null(await new PostgresCourierOwnProfile(db).GetAsync(customerPrincipal,default));
        }
    }
}
