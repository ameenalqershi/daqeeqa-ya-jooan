using Microsoft.Extensions.Configuration;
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
public sealed class PostgresAccountAdministrationTests
{
    private sealed class Clock : IClock { public DateTimeOffset UtcNow => DateTimeOffset.UtcNow; }
    private static DaqeeqaDbContext Db() => new(new DbContextOptionsBuilder<DaqeeqaDbContext>()
        .UseNpgsql(Environment.GetEnvironmentVariable("DAQEEQA_OTP_TEST_DB") ?? throw new InvalidOperationException("Disposable database required.")).Options);
    private static PostgresAccountAdministration Service(DaqeeqaDbContext db) => new(db,new Clock(),new PostgresStaffPermissionService(db));
    private static async Task<User> AddUser(DaqeeqaDbContext db,params string[] codes)
    {
        var phone="+9677"+System.Security.Cryptography.RandomNumberGenerator.GetInt32(100000000).ToString("D8",System.Globalization.CultureInfo.InvariantCulture);
        var user=new User { Phone=phone,Name="Synthetic",Status="Active",CreatedAt=DateTimeOffset.UtcNow };
        db.Add(user);
        foreach(var code in codes)
        {
            var role=await db.Set<Role>().SingleOrDefaultAsync(r=>r.Code==code);
            if(role is null) { role=new Role {Code=code,Name=code}; db.Add(role); }
            db.Add(new UserRole {UserId=user.Id,RoleId=role.Id,AssignedAt=DateTimeOffset.UtcNow});
        }
        await db.SaveChangesAsync();
        return user;
    }

    [Fact]
    public async Task AccountBlockingIsAuditedRevokesSessionsAndPreservesLastAdministrator()
    {
        Guid adminA,adminB,customer,supervisor,accountant;
        string phone;
        SessionTokens tokens;
        await using(var db=Db())
        {
            await db.Database.MigrateAsync();
            adminA=(await AddUser(db,"admin","administrator")).Id;
            adminB=(await AddUser(db,"admin","administrator")).Id;
            supervisor=(await AddUser(db,"admin","supervisor")).Id;
            accountant=(await AddUser(db,"admin","accountant")).Id;
            var c=await AddUser(db,"customer"); customer=c.Id; phone=c.Phone;
            tokens=Assert.IsType<SessionTokens>(await new PostgresSessionService(db,new Clock()).IssueForVerifiedUserAsync(customer,AuthAudience.Customer,default));
        }
        string version;
        await using(var db=Db())
        {
            var service=Service(db);
            Assert.Null(await service.ListAsync(accountant,AccountGroup.Customers,0,100,default));
            Assert.Null(await service.ListAsync(supervisor,AccountGroup.Staff,0,100,default));
            var list=Assert.IsType<AccountPage>(await service.ListAsync(supervisor,AccountGroup.Customers,0,100,default));
            var c=Assert.Single(list.Items,i=>i.Id==customer);
            Assert.Equal(ProfileRules.MaskPhone(phone),c.MaskedPhone);
            Assert.NotEqual(phone,c.MaskedPhone);
            version=c.Version;
            Assert.Equal(AccountOutcome.Forbidden,(await service.SetStatusAsync(supervisor,customer,"Blocked",version,"denied",default)).Outcome);
            var details=new PostgresAccountDirectoryDetails(db,new PostgresStaffPermissionService(db));
            Assert.Equal(AccountOutcome.Forbidden,(await details.GetAsync(accountant,customer,AccountGroup.Customers,default)).Outcome);
            Assert.Equal(AccountOutcome.Forbidden,(await details.GetAsync(supervisor,adminA,AccountGroup.Staff,default)).Outcome);
            var customerDetails=Assert.IsType<AccountDirectoryDetail>((await details.GetAsync(supervisor,customer,AccountGroup.Customers,default)).Detail);
            Assert.Equal(ProfileRules.MaskPhone(phone),customerDetails.MaskedPhone);
            Assert.Equal("customer",Assert.Single(customerDetails.Roles));
            var staffDetails=Assert.IsType<AccountDirectoryDetail>((await details.GetAsync(adminA,supervisor,AccountGroup.Staff,default)).Detail);
            Assert.Equal("supervisor",Assert.Single(staffDetails.Roles));
            Assert.Equal(AccountOutcome.NotFound,(await details.GetAsync(adminA,customer,AccountGroup.Staff,default)).Outcome);
        }
        var correlation=Guid.NewGuid().ToString();
        AccountSummary blocked;
        await using(var db=Db())
        {
            blocked=Assert.IsType<AccountSummary>((await Service(db).SetStatusAsync(adminA,customer,"Blocked",version,correlation,default)).Account);
            Assert.Equal("Blocked",blocked.Status);
            Assert.NotEqual(version,blocked.Version);
            Assert.Null(await new PostgresSessionService(db,new Clock()).AuthenticateAsync(tokens.AccessToken,AuthAudience.Customer,default));
            Assert.Null(await new PostgresSessionService(db,new Clock()).RefreshAsync(tokens.RefreshToken,AuthAudience.Customer,default));
            Assert.Equal("account.blocked",(await db.Set<AuditEntry>().SingleAsync(a=>a.CorrelationId==correlation)).Action);
            Assert.Equal(AccountOutcome.Conflict,(await Service(db).SetStatusAsync(adminA,customer,"Active",version,"stale",default)).Outcome);
        }
        await using(var db=Db())
        {
            Assert.Equal(AccountOutcome.Success,(await Service(db).SetStatusAsync(adminA,customer,"Active",blocked.Version,"restore",default)).Outcome);
            Assert.Null(await new PostgresSessionService(db,new Clock()).AuthenticateAsync(tokens.AccessToken,AuthAudience.Customer,default));
            Assert.Null(await new PostgresSessionService(db,new Clock()).RefreshAsync(tokens.RefreshToken,AuthAudience.Customer,default));
            Assert.All(await db.Set<Session>().Where(s=>s.UserId==customer).ToListAsync(),s=>Assert.NotNull(s.RevokedAt));
        }
        string aVersion,bVersion;
        await using(var db=Db())
        {
            var staff=Assert.IsType<AccountPage>(await Service(db).ListAsync(adminA,AccountGroup.Staff,0,100,default));
            aVersion=Assert.Single(staff.Items,i=>i.Id==adminA).Version;
            bVersion=Assert.Single(staff.Items,i=>i.Id==adminB).Version;
        }
        async Task<AccountResult> Block(Guid actor,Guid target,string v)
        {
            await using var db=Db();
            return await Service(db).SetStatusAsync(actor,target,"Blocked",v,Guid.NewGuid().ToString(),default);
        }
        var results=await Task.WhenAll(Block(adminA,adminB,bVersion),Block(adminB,adminA,aVersion));
        Assert.Single(results,r=>r.Outcome==AccountOutcome.Success);
        Assert.Single(results,r=>r.Outcome==AccountOutcome.Forbidden);
        var survivor=results[0].Outcome==AccountOutcome.Success?adminA:adminB;
        var survivorVersion=survivor==adminA?aVersion:bVersion;
        Assert.Equal(AccountOutcome.LastAdministrator,(await Block(survivor,survivor,survivorVersion)).Outcome);
    }
    [Fact]
    public async Task ProvisioningUsesExplicitRolesAndPendingCourierIdentity()
    {
        Guid actor;
        await using(var db=Db())
        {
            await db.Database.MigrateAsync();
            actor=(await AddUser(db,"admin","administrator")).Id;
        }
        try
        {
            var config=new Microsoft.Extensions.Configuration.ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string,string?>{
                    ["Identity:DocumentEncryptionKey"]=Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32))
                }).Build();
            string Phone()=>"+9677"+System.Security.Cryptography.RandomNumberGenerator.GetInt32(100000000).ToString("D8",System.Globalization.CultureInfo.InvariantCulture);
            var staffPhone=Phone();var courierPhone=Phone();
            Guid staffId;
            string version;
            await using(var db=Db())
            {
                var service=new PostgresStaffProvisioning(db,new Clock(),new PostgresStaffPermissionService(db),config);
                var created=await service.CreateAsync(actor,new("Synthetic",staffPhone,null,"Synthetic-only-123","supervisor",null),"staff-provision",default);
                var staff=Assert.IsType<AccountSummary>(created.Account);
                staffId=staff.Id;version=staff.Version;
                Assert.Equal(AccountOutcome.Success,created.Outcome);
                Assert.Equal("Active",staff.Status);
                Assert.NotEqual(staffPhone,staff.MaskedPhone);
                Assert.Equal(AccountOutcome.Conflict,(await service.CreateAsync(actor,new("Duplicate",staffPhone,null,"Synthetic-only-123","accountant",null),"duplicate",default)).Outcome);
                Assert.True(await new PostgresStaffPermissionService(db).AllowsAsync(staffId,StaffPermission.ManageCouriers,default));
            }
            await using(var db=Db())
            {
                var service=new PostgresStaffProvisioning(db,new Clock(),new PostgresStaffPermissionService(db),config);
                Assert.Equal(AccountOutcome.Forbidden,(await service.CreateAsync(staffId,new("Synthetic",Phone(),null,"Synthetic-only-123","administrator",null),"denied",default)).Outcome);
                var result=await service.ChangeRoleAsync(actor,staffId,"support",version,"role-change",default);
                Assert.Equal(AccountOutcome.Success,result.Outcome);
                Assert.NotEqual(version,result.Account!.Version);
                Assert.False(await new PostgresStaffPermissionService(db).AllowsAsync(staffId,StaffPermission.ManageCouriers,default));
                Assert.Equal(AccountOutcome.Conflict,(await service.ChangeRoleAsync(actor,staffId,"accountant",version,"stale",default)).Outcome);
            }
            await using(var db=Db())
            {
                var service=new PostgresStaffProvisioning(db,new Clock(),new PostgresStaffPermissionService(db),config);
                var result=await service.CreateAsync(actor,new("Synthetic",courierPhone,null,null,"courier","motorcycle","SYNTHETIC123"),"courier-provision",default);
                var courier=Assert.IsType<AccountSummary>(result.Account);
                Assert.Equal("Pending",courier.Status);
                var profile=await db.Set<CourierProfile>().SingleAsync(c=>c.UserId==courier.Id);
                Assert.Equal("Pending",profile.Status);
                Assert.Equal("****23",profile.MaskedIdentityNumber);
                Assert.NotNull(profile.ProtectedIdentityNumber);
                Assert.DoesNotContain("SYNTHETIC123",profile.ProtectedIdentityNumber);
                Assert.Null((await db.Set<User>().SingleAsync(u=>u.Id==courier.Id)).StaffPasswordHash);
                Assert.Equal(AccountOutcome.Invalid,(await Service(db).SetStatusAsync(actor,courier.Id,"Active",courier.Version,"bypass",default)).Outcome);
                Assert.Null(await new PostgresSessionService(db,new Clock()).IssueForVerifiedUserAsync(courier.Id,AuthAudience.Courier,default));
                Assert.Equal(3,await db.Set<AuditEntry>().CountAsync(a=>a.ActorId==actor));
                var reviewService=new PostgresCourierReview(db,new Clock(),new PostgresStaffPermissionService(db),config);
                var rejected=Assert.IsType<CourierReview>((await reviewService.ReviewAsync(actor,courier.Id,"Rejected",null,courier.Version,"reject-review",default)).Review);
                Assert.Equal("Rejected",rejected.ReviewStatus);
                Assert.Equal("Pending",rejected.AccountStatus);
                Assert.Equal(AccountOutcome.Forbidden,(await reviewService.ReopenAsync(staffId,courier.Id,rejected.Version,"denied-reopen",default)).Outcome);
                Assert.Equal(AccountOutcome.Conflict,(await reviewService.ReopenAsync(actor,courier.Id,courier.Version,"stale-reopen",default)).Outcome);
                var reopened=Assert.IsType<CourierReview>((await reviewService.ReopenAsync(actor,courier.Id,rejected.Version,"reopen-review",default)).Review);
                Assert.Equal("Pending",reopened.ReviewStatus);
                Assert.Equal("Pending",reopened.AccountStatus);
                Assert.NotEqual(rejected.Version,reopened.Version);
                Assert.Equal("****23",reopened.MaskedIdentityNumber);
                Assert.Equal(AccountOutcome.Invalid,(await reviewService.ReopenAsync(actor,courier.Id,reopened.Version,"repeat-reopen",default)).Outcome);
                Assert.Equal(1,await db.Set<AuditEntry>().CountAsync(a=>a.TargetId==courier.Id&&a.Action=="courier.identity.reopened"));
                var administration=new PostgresAccountAdministration(db,new Clock(),new PostgresStaffPermissionService(db));
                var blocked=Assert.IsType<AccountSummary>((await administration.SetStatusAsync(actor,courier.Id,"Blocked",reopened.Version,"block-pending",default)).Account);
                Assert.Equal("Blocked",blocked.Status);
                Assert.Equal(AccountOutcome.Invalid,(await administration.SetStatusAsync(actor,courier.Id,"Active",blocked.Version,"deny-activation",default)).Outcome);
                Assert.Equal(AccountOutcome.Invalid,(await administration.SetStatusAsync(actor,courier.Id,"Pending",blocked.Version,"legacy-contract",default)).Outcome);
                Assert.Equal(AccountOutcome.Forbidden,(await administration.RestorePendingAsync(staffId,courier.Id,blocked.Version,"denied-restore",default)).Outcome);
                Assert.Equal(AccountOutcome.Conflict,(await administration.RestorePendingAsync(actor,courier.Id,reopened.Version,"stale-restore",default)).Outcome);
                var restored=Assert.IsType<AccountSummary>((await administration.RestorePendingAsync(actor,courier.Id,blocked.Version,"restore-pending",default)).Account);
                Assert.Equal("Pending",restored.Status);
                Assert.NotEqual(blocked.Version,restored.Version);
                Assert.Equal("Pending",(await reviewService.GetAsync(actor,courier.Id,default)).Review!.ReviewStatus);
                Assert.Equal(1,await db.Set<AuditEntry>().CountAsync(a=>a.TargetId==courier.Id&&a.Action=="account.restored_pending"));


            }
        }
        finally
        {
            // Remove only this synthetic administrator from the active fixture population.
            await using var db=Db();
            await db.Set<User>().Where(u=>u.Id==actor).ExecuteUpdateAsync(s=>s.SetProperty(u=>u.Status,"Blocked"));
        }
    }
}
