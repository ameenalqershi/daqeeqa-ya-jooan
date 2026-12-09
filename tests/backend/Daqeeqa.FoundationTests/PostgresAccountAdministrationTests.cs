using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Hosting;
using Npgsql;
using Daqeeqa.Application.Catalog;
using Daqeeqa.Domain.Catalog;
using Daqeeqa.Infrastructure.Catalog;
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
    private sealed class CatalogHttpFactory:WebApplicationFactory<Program>
    {
        protected override IHost CreateHost(IHostBuilder builder)
        {
            var connection=new NpgsqlConnectionStringBuilder(Environment.GetEnvironmentVariable("DAQEEQA_OTP_TEST_DB")
                ??throw new InvalidOperationException("Disposable database required."));
            builder.UseEnvironment("Development");
            builder.ConfigureHostConfiguration(config=>config.AddInMemoryCollection(new Dictionary<string,string?>
            {
                ["Database:Host"]=connection.Host,["Database:Port"]=connection.Port.ToString(System.Globalization.CultureInfo.InvariantCulture),
                ["Database:Name"]=connection.Database,["Database:User"]=connection.Username,["Database:Password"]=connection.Password
            }));
            return base.CreateHost(builder);
        }
    }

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
            var search=new PostgresCustomerDirectorySearch(db,new PostgresStaffPermissionService(db));
            var matching=Assert.IsType<AccountPage>((await search.SearchAsync(supervisor,"Synthetic",0,100,default)).Page);
            Assert.Equal(ProfileRules.MaskPhone(phone),Assert.Single(matching.Items,x=>x.Id==customer).MaskedPhone);
            Assert.DoesNotContain(matching.Items,x=>x.Id==adminA||x.Id==supervisor||x.Id==accountant);
            Assert.Equal(AccountOutcome.Forbidden,(await search.SearchAsync(accountant,"Synthetic",0,100,default)).Outcome);
            Assert.Equal(AccountOutcome.Forbidden,(await search.SearchAsync(customer,"Synthetic",0,100,default)).Outcome);
            Assert.Equal(AccountOutcome.Invalid,(await search.SearchAsync(adminA," ",0,100,default)).Outcome);
            Assert.Empty((await search.SearchAsync(adminA,"Synthetic%_",0,100,default)).Page!.Items);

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
            var staffDirectory=new PostgresStaffRoleDirectory(db,new PostgresStaffPermissionService(db));
            var staffPage=Assert.IsType<StaffRolePage>((await staffDirectory.ListAsync(adminA,0,100,default)).Page);
            Assert.Equal("administrator",Assert.Single(Assert.Single(staffPage.Items,x=>x.Id==adminA).Roles));
            Assert.Equal("supervisor",Assert.Single(Assert.Single(staffPage.Items,x=>x.Id==supervisor).Roles));
            Assert.Equal("accountant",Assert.Single(Assert.Single(staffPage.Items,x=>x.Id==accountant).Roles));
            Assert.DoesNotContain(staffPage.Items,x=>x.Id==customer);
            foreach(var denied in new[]{supervisor,accountant,customer,Guid.NewGuid()})
                Assert.Equal(AccountOutcome.Forbidden,(await staffDirectory.ListAsync(denied,0,10,default)).Outcome);
            var pageOne=Assert.IsType<StaffRolePage>((await staffDirectory.ListAsync(adminA,0,1,default)).Page);
            var pageTwo=Assert.IsType<StaffRolePage>((await staffDirectory.ListAsync(adminA,1,1,default)).Page);
            Assert.True(pageOne.HasMore);
            Assert.NotEqual(Assert.Single(pageOne.Items).Id,Assert.Single(pageTwo.Items).Id);
            Assert.Equal(AccountOutcome.Invalid,(await staffDirectory.ListAsync(adminA,0,101,default)).Outcome);

            Assert.Equal(AccountOutcome.NotFound,(await details.GetAsync(adminA,customer,AccountGroup.Staff,default)).Outcome);
            // Real PostgreSQL role memberships, not a substituted permission service.
            var directory=new PostgresAdminCatalogDirectory(db,new PostgresStaffPermissionService(db));
            var prefix="Admin catalog "+Guid.NewGuid().ToString("N");
            var restaurant=new Restaurant{Name=prefix,Status="Draft",CreatedAt=DateTimeOffset.UtcNow};
            var category=new Category{Name=prefix,IsActive=false,SortOrder=0};
            var menu=new Menu{RestaurantId=restaurant.Id,Name=prefix,IsActive=false};
            var meal=new Meal{MenuId=menu.Id,CategoryId=category.Id,Name=prefix+" A%_literal",Currency="YER",AmountMinor=100,IsAvailable=false};
            var other=new Meal{MenuId=menu.Id,CategoryId=category.Id,Name=prefix+" B",Currency="YER",AmountMinor=200,IsAvailable=true};
            db.AddRange(restaurant,category,menu,meal,other);
            await db.SaveChangesAsync();
            var restaurants=Assert.IsType<CatalogPage<RestaurantDirectoryItem>>((await directory.RestaurantsAsync(adminA,prefix,0,1,default)).Value);
            Assert.Equal("Draft",Assert.Single(restaurants.Items).Status);
            Assert.False(restaurants.HasMore);
            var cats=Assert.IsType<CatalogPage<CategoryAdminView>>((await directory.CategoriesAsync(adminA,prefix,0,1,default)).Value);
            Assert.False(Assert.Single(cats.Items).IsActive);
            var menus=Assert.IsType<CatalogPage<MenuAdminView>>((await directory.MenusAsync(adminA,restaurant.Id,null,0,1,default)).Value);
            Assert.False(Assert.Single(menus.Items).IsActive);
            var page=Assert.IsType<CatalogPage<MealDirectoryItem>>((await directory.MealsAsync(adminA,restaurant.Id,category.Id,prefix,0,1,default)).Value);
            Assert.True(page.HasMore);
            Assert.Equal(meal.Id,Assert.Single(page.Items).Id);
            Assert.False(Assert.Single(page.Items).IsAvailable);
            var next=Assert.IsType<CatalogPage<MealDirectoryItem>>((await directory.MealsAsync(adminA,restaurant.Id,category.Id,prefix,1,1,default)).Value);
            Assert.Equal(other.Id,Assert.Single(next.Items).Id);
            Assert.False(next.HasMore);
            var exact=Assert.IsType<CatalogPage<MealDirectoryItem>>((await directory.MealsAsync(adminA,restaurant.Id,category.Id,prefix+" A%_",0,10,default)).Value);
            Assert.Equal(meal.Id,Assert.Single(exact.Items).Id);
            Assert.Equal(CatalogWriteOutcome.NotFound,(await directory.MenusAsync(adminA,Guid.NewGuid(),null,0,10,default)).Outcome);
            Assert.Equal(CatalogWriteOutcome.Invalid,(await directory.RestaurantsAsync(adminA,null,0,101,default)).Outcome);
            // Exercise the actual HTTP pipeline on the same disposable database and synthetic roles.
            var sessions=new PostgresSessionService(db,new Clock());
            var adminSession=Assert.IsType<SessionTokens>(await sessions.IssueForVerifiedUserAsync(adminA,AuthAudience.Admin,default));
            var supervisorSession=Assert.IsType<SessionTokens>(await sessions.IssueForVerifiedUserAsync(supervisor,AuthAudience.Admin,default));
            var accountantSession=Assert.IsType<SessionTokens>(await sessions.IssueForVerifiedUserAsync(accountant,AuthAudience.Admin,default));
            await using(var factory=new CatalogHttpFactory())
            using(var http=factory.CreateClient())
            {
                const string root="/api/v1/admin";
                string[] paths=["/restaurants","/categories","/restaurants/"+restaurant.Id+"/menus","/meals",
                    "/restaurants/"+restaurant.Id,"/categories/"+category.Id,"/menus/"+menu.Id,"/meals/"+meal.Id];
                foreach(var path in paths)Assert.Equal(HttpStatusCode.Unauthorized,(await http.GetAsync(root+path)).StatusCode);
                http.DefaultRequestHeaders.Authorization=new("Bearer",tokens.AccessToken);
                foreach(var path in paths)Assert.Equal(HttpStatusCode.Unauthorized,(await http.GetAsync(root+path)).StatusCode);
                foreach(var deniedToken in new[]{supervisorSession.AccessToken,accountantSession.AccessToken})
                {
                    http.DefaultRequestHeaders.Authorization=new("Bearer",deniedToken);
                    foreach(var path in paths)Assert.Equal(HttpStatusCode.Forbidden,(await http.GetAsync(root+path)).StatusCode);
                }
                http.DefaultRequestHeaders.Authorization=new("Bearer",adminSession.AccessToken);
                var r=Assert.IsType<CatalogPage<RestaurantDirectoryItem>>(await http.GetFromJsonAsync<CatalogPage<RestaurantDirectoryItem>>(root+"/restaurants?q="+Uri.EscapeDataString(prefix)));
                Assert.Equal(restaurant.Id,Assert.Single(r.Items).Id);
                var cpage=Assert.IsType<CatalogPage<CategoryAdminView>>(await http.GetFromJsonAsync<CatalogPage<CategoryAdminView>>(root+"/categories?q="+Uri.EscapeDataString(prefix)));
                Assert.Equal(category.Id,Assert.Single(cpage.Items).Id);
                var mpage=Assert.IsType<CatalogPage<MenuAdminView>>(await http.GetFromJsonAsync<CatalogPage<MenuAdminView>>(root+"/restaurants/"+restaurant.Id+"/menus"));
                Assert.Equal(menu.Id,Assert.Single(mpage.Items).Id);
                var mealPage=Assert.IsType<CatalogPage<MealDirectoryItem>>(await http.GetFromJsonAsync<CatalogPage<MealDirectoryItem>>(root+"/meals?restaurantId="+restaurant.Id+"&categoryId="+category.Id+"&q="+Uri.EscapeDataString(prefix+" A%_")));
                Assert.Equal(meal.Id,Assert.Single(mealPage.Items).Id);
                foreach(var path in paths.Skip(4))
                {
                    using var response=await http.GetAsync(root+path);
                    Assert.Equal(HttpStatusCode.OK,response.StatusCode);
                    Assert.True(response.Headers.CacheControl?.NoStore);
                    Assert.NotNull(response.Headers.ETag);
                }
                using var detailResponse=await http.GetAsync(root+"/meals/"+meal.Id);
                var mealDetail=Assert.IsType<MealAdminView>(await detailResponse.Content.ReadFromJsonAsync<MealAdminView>());
                Assert.Equal(meal.Id,mealDetail.Id);
                Assert.Equal(string.Concat('"',mealDetail.Version,'"'),detailResponse.Headers.ETag?.Tag);
                Assert.False(mealDetail.IsAvailable);
                Assert.Equal(HttpStatusCode.NotFound,(await http.GetAsync(root+"/meals/"+Guid.NewGuid())).StatusCode);
                Assert.Equal(HttpStatusCode.BadRequest,(await http.GetAsync(root+"/meals?pageSize=101")).StatusCode);
                http.DefaultRequestHeaders.Authorization=new("Bearer",tokens.AccessToken);
                Assert.Equal(HttpStatusCode.NotFound,(await http.GetAsync("/api/v1/restaurants/"+restaurant.Id)).StatusCode);
                Assert.Equal(HttpStatusCode.NotFound,(await http.GetAsync("/api/v1/meals/"+meal.Id)).StatusCode);
            }
            foreach(var denied in new[]{supervisor,accountant,customer,Guid.NewGuid()})
            {
                Assert.Equal(CatalogWriteOutcome.Forbidden,(await directory.RestaurantsAsync(denied,null,0,10,default)).Outcome);
                Assert.Equal(CatalogWriteOutcome.Forbidden,(await directory.CategoriesAsync(denied,null,0,10,default)).Outcome);
                Assert.Equal(CatalogWriteOutcome.Forbidden,(await directory.MenusAsync(denied,restaurant.Id,null,0,10,default)).Outcome);
                Assert.Equal(CatalogWriteOutcome.Forbidden,(await directory.MealsAsync(denied,restaurant.Id,category.Id,null,0,10,default)).Outcome);
            }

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
        await using(var db=Db())
        {
            var directory=new PostgresAdminCatalogDirectory(db,new PostgresStaffPermissionService(db));
            var suspended=survivor==adminA?adminB:adminA;
            Assert.Equal(CatalogWriteOutcome.Forbidden,(await directory.RestaurantsAsync(suspended,null,0,10,default)).Outcome);
            Assert.Equal(CatalogWriteOutcome.Success,(await directory.RestaurantsAsync(survivor,null,0,10,default)).Outcome);
        }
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
