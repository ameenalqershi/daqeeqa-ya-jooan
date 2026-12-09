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
    public async Task ProvisioningRequiresAdministratorAndCourierRemainsPending()
    {
        Guid owner, supervisor;
        await using(var db=Db())
        {
            await db.Database.MigrateAsync();
            owner=(await AddUser(db,"admin","administrator")).Id;
            supervisor=(await AddUser(db,"admin","supervisor")).Id;
        }
        string Phone()=>"+9677"+System.Security.Cryptography.RandomNumberGenerator.GetInt32(100000000).ToString("D8",System.Globalization.CultureInfo.InvariantCulture);
        var phone=Phone();
        var fixtureCredential=Guid.NewGuid().ToString("N");
        try
        {
            await using var db=Db();
            var clock=new Clock();
            var permissions=new PostgresStaffPermissionService(db);
            var service=new PostgresStaffProvisioning(db,clock,permissions);
            Assert.Equal(AccountOutcome.Forbidden,(await service.CreateAsync(supervisor,phone,"Synthetic",null,fixtureCredential,"supervisor",null,"denied",default)).Outcome);
            var staff=Assert.IsType<ProvisionedAccount>((await service.CreateAsync(owner,phone,"Synthetic",null,fixtureCredential,"supervisor",null,"created",default)).Account);
            Assert.Equal("supervisor",staff.Role);
            Assert.Equal("Active",staff.Status);
            Assert.NotEqual(phone,staff.MaskedPhone);
            Assert.Equal(AccountOutcome.Conflict,(await service.CreateAsync(owner,phone,"Duplicate",null,fixtureCredential,"accountant",null,"duplicate",default)).Outcome);
            Assert.True(await permissions.AllowsAsync(staff.Id,StaffPermission.ManageCouriers,default));
            var changed=Assert.IsType<ProvisionedAccount>((await service.ChangeRoleAsync(owner,staff.Id,"accountant",staff.Version,"changed",default)).Account);
            Assert.NotEqual(staff.Version,changed.Version);
            Assert.False(await permissions.AllowsAsync(staff.Id,StaffPermission.ManageCouriers,default));
            Assert.True(await permissions.AllowsAsync(staff.Id,StaffPermission.ReadFinance,default));
            Assert.Equal(AccountOutcome.Conflict,(await service.ChangeRoleAsync(owner,staff.Id,"supervisor",staff.Version,"stale",default)).Outcome);
            var courier=Assert.IsType<ProvisionedAccount>((await service.CreateAsync(owner,Phone(),"Synthetic courier",null,fixtureCredential,"courier","motorcycle","courier-created",default)).Account);
            Assert.Equal("Pending",courier.Status);
            Assert.Equal("Pending",(await db.Set<CourierProfile>().SingleAsync(p=>p.UserId==courier.Id)).Status);
            Assert.Equal(AccountOutcome.Invalid,(await Service(db).SetStatusAsync(owner,courier.Id,"Active",courier.Version,"premature",default)).Outcome);
            Assert.Equal(3,await db.Set<AuditEntry>().CountAsync(a=>a.ActorId==owner));
        }
        finally
        {
            // Remove only the temporary administrator membership so the shared
            // last-administrator test retains its isolated precondition.
            await using var cleanup=Db();
            await cleanup.Set<UserRole>().Where(m=>m.UserId==owner).ExecuteDeleteAsync();
        }
    }
}
