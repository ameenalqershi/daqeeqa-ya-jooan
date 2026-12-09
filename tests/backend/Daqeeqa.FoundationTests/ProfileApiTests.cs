using Daqeeqa.Application.Catalog;
using System.Net;
using System.Net.Http.Json;
using Daqeeqa.Application.Identity;
using Daqeeqa.Domain.Identity;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Daqeeqa.FoundationTests;

public sealed class ProfileApiTests
{
    private static readonly Guid Owner = Guid.NewGuid();
    private sealed class Sessions : ISessionService
    {
        public Task<SessionPrincipal?> AuthenticateAsync(string accessToken,AuthAudience audience,CancellationToken ct)
            => Task.FromResult<SessionPrincipal?>(accessToken == "customer-test" && audience == AuthAudience.Customer
                || accessToken == "courier-test" && audience == AuthAudience.Courier
                || accessToken == "admin-test" && audience == AuthAudience.Admin
                ? new(Owner,audience) : null);
        public Task<SessionTokens?> IssueForVerifiedUserAsync(Guid userId,AuthAudience audience,CancellationToken ct) => throw new NotSupportedException();
        public Task<SessionTokens?> RefreshAsync(string refreshToken,AuthAudience audience,CancellationToken ct) => throw new NotSupportedException();
        public Task RevokeAsync(string refreshToken,AuthAudience audience,CancellationToken ct) => throw new NotSupportedException();
    }
    private sealed class Profiles : IProfileService
    {
        public Task<OwnProfile?> GetAsync(SessionPrincipal principal,CancellationToken ct)
            => Task.FromResult<OwnProfile?>(new(principal.UserId,"Synthetic","+967777123456",null,
                AudiencePolicy.RoleCode(principal.Audience),"v1"));
        public Task<ProfileUpdateResult> UpdateAsync(SessionPrincipal principal,string? name,string? email,string version,string correlationId,CancellationToken ct)
            => Task.FromResult(version != "v1" ? new ProfileUpdateResult(ProfileOutcome.Conflict)
                : new ProfileUpdateResult(ProfileOutcome.Updated,new(principal.UserId,name!,"+967777123456",email,"customer","v2")));
    }
    private sealed class Accounts : IAccountAdministration
    {
        public Task<AccountPage?> ListAsync(Guid actorId,AccountGroup group,int offset,int pageSize,CancellationToken ct)
            => Task.FromResult<AccountPage?>(group==AccountGroup.Staff?null:new([new(Owner,"Synthetic","+967*****3456","Active","v1")],offset,false));
        public Task<AccountResult> SetStatusAsync(Guid actorId,Guid targetId,string status,string version,string correlationId,CancellationToken ct)
            => Task.FromResult(new AccountResult(version=="v1"?AccountOutcome.LastAdministrator:AccountOutcome.Conflict));
    }
    private sealed class Preferences : IUserPreferences
    {
        public Task<PreferencesResult> GetAsync(SessionPrincipal principal,CancellationToken ct)
            =>Task.FromResult(new PreferencesResult(ProfileOutcome.Updated,new("ar",true,false,principal.Audience==AuthAudience.Courier?false:null,"initial")));
        public Task<PreferencesResult> UpdateAsync(SessionPrincipal principal,string language,bool notifications,bool reduceMotion,bool? location,string version,CancellationToken ct)
            =>Task.FromResult(version!="initial"?new PreferencesResult(ProfileOutcome.Conflict)
                :!UserPreference.IsValid(principal.Audience,language,location)?new PreferencesResult(ProfileOutcome.Invalid)
                :new PreferencesResult(ProfileOutcome.Updated,new(language,notifications,reduceMotion,location,"next")));
    }
    private sealed class CourierProfileReader : ICourierOwnProfile
    {
        public Task<CourierOwnProfile?> GetAsync(SessionPrincipal principal,CancellationToken ct)
            =>Task.FromResult<CourierOwnProfile?>(principal.UserId==Owner&&principal.Audience==AuthAudience.Courier
                ?new("motorcycle",[new("identity","****23","Approved")]):null);
    }
    private sealed class DirectoryDetails : IAccountDirectoryDetails
    {
        public Task<AccountDirectoryResult> GetAsync(Guid actorId,Guid targetId,AccountGroup group,CancellationToken ct)
            =>Task.FromResult(targetId!=Owner?new AccountDirectoryResult(AccountOutcome.NotFound)
                :new AccountDirectoryResult(AccountOutcome.Success,new(Owner,"Synthetic","+967*****3456","Active","v1",
                    group==AccountGroup.Staff?["supervisor"]:["customer"])));
    }
    private sealed class ReviewService : ICourierReview
    {
        public Task<CourierReviewResult> GetAsync(Guid actorId,Guid userId,CancellationToken ct)
            =>Task.FromResult(new CourierReviewResult(AccountOutcome.Success,new(userId,"Synthetic","motorcycle","****23","Rejected","Pending","v1")));
        public Task<CourierReviewResult> ReviewAsync(Guid actorId,Guid userId,string decision,string? identityNumber,string version,string correlationId,CancellationToken ct)
            =>Task.FromResult(new CourierReviewResult(AccountOutcome.Forbidden));
        public Task<CourierReviewResult> ReopenAsync(Guid actorId,Guid userId,string version,string correlationId,CancellationToken ct)
            =>Task.FromResult(version!="v1"?new CourierReviewResult(AccountOutcome.Conflict):
                new CourierReviewResult(AccountOutcome.Success,new(userId,"Synthetic","motorcycle","****23","Pending","Pending","v2")));
    }
    private sealed class PendingRestoration : IPendingCourierRestoration
    {
        public Task<AccountResult> RestorePendingAsync(Guid actorId,Guid targetId,string version,string correlationId,CancellationToken ct)
            =>Task.FromResult(version!="v1"?new AccountResult(AccountOutcome.Conflict):
                new AccountResult(AccountOutcome.Success,new(targetId,"Synthetic","+967*****3456","Pending","v2")));
    }
    private sealed class CatalogReader : ICustomerCatalogReader
    {
        public Task<CatalogPage<CustomerRestaurant>> BrowseRestaurantsAsync(string term,int offset,int pageSize,CancellationToken ct)
            =>Task.FromResult(new CatalogPage<CustomerRestaurant>([new(Owner,term,"Synthetic street",true)],offset,false));
        public Task<CustomerRestaurant?> RestaurantAsync(Guid id,CancellationToken ct)
            =>Task.FromResult<CustomerRestaurant?>(id==Owner?new(id,"Synthetic","Synthetic street",true):null);
        public Task<CatalogPage<CategoryRead>> CategoriesAsync(int offset,int pageSize,CancellationToken ct)
            =>Task.FromResult(new CatalogPage<CategoryRead>([new(Owner,"Synthetic",0)],offset,false));
        public Task<CatalogPage<CustomerMeal>?> BrowseMealsAsync(Guid? restaurantId,Guid? categoryId,string term,int offset,int pageSize,CancellationToken ct)
            =>Task.FromResult<CatalogPage<CustomerMeal>?>(restaurantId.HasValue&&restaurantId!=Owner?null:
                new([new(Owner,Owner,categoryId??Owner,term,null,1200,"YER",true)],offset,false));
        public Task<CustomerMealDetail?> CustomerMealAsync(Guid mealId,CancellationToken ct)
            =>Task.FromResult<CustomerMealDetail?>(mealId==Owner?new(new(Owner,Owner,Owner,"Synthetic",null,1200,"YER",true),[],true):null);
    }
    private sealed class Factory : WebApplicationFactory<Program>
    {
        protected override IHost CreateHost(IHostBuilder builder)
        {
            builder.UseEnvironment("Development");
            builder.ConfigureHostConfiguration(config => config.AddInMemoryCollection(new Dictionary<string,string?>
            {
                ["Database:Host"]="localhost",["Database:Name"]="synthetic",["Database:User"]="synthetic",["Database:Password"]="test-only"
            }));
            return base.CreateHost(builder);
        }
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.ConfigureServices(s => { s.AddSingleton<ISessionService,Sessions>(); s.AddSingleton<IProfileService,Profiles>(); s.AddSingleton<IUserPreferences,Preferences>(); s.AddSingleton<ICourierOwnProfile,CourierProfileReader>(); s.AddSingleton<IAccountAdministration,Accounts>(); s.AddSingleton<IAccountDirectoryDetails,DirectoryDetails>(); s.AddSingleton<ICourierReview,ReviewService>(); s.AddSingleton<IPendingCourierRestoration,PendingRestoration>(); s.AddSingleton<ICustomerCatalogReader,CatalogReader>(); });
        }
    }

    [Fact]
    public async Task AnonymousProfileReadAndWriteAreDenied()
    {
        await using var factory = new Factory();
        using var client = factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized,(await client.GetAsync("/api/v1/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,(await client.PatchAsJsonAsync("/api/v1/me",new {name="Synthetic",email=(string?)null})).StatusCode);
    }

    [Fact]
    public async Task OwnProfileUsesSessionIdentityAndRejectsExtraneousIdentityFields()
    {
        await using var factory = new Factory();
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer","customer-test");
        using var read = await client.GetAsync("/api/v1/me");
        Assert.Equal(HttpStatusCode.OK,read.StatusCode);
        Assert.Equal(Owner,(await read.Content.ReadFromJsonAsync<OwnProfile>())!.Id);
        Assert.Equal("\"v1\"",read.Headers.ETag?.Tag);
        using var missing = await client.PatchAsJsonAsync("/api/v1/me",new {name="Synthetic",email=(string?)null});
        Assert.Equal((HttpStatusCode)428,missing.StatusCode);
        client.DefaultRequestHeaders.IfMatch.ParseAdd("\"v1\"");
        using var bad = await client.PatchAsJsonAsync("/api/v1/me",new {name="Synthetic",email=(string?)null,userId=Guid.NewGuid()});
        Assert.Equal(HttpStatusCode.BadRequest,bad.StatusCode);
        using var ok = await client.PatchAsJsonAsync("/api/v1/me",new {name="Updated",email=(string?)null});
        Assert.Equal(HttpStatusCode.OK,ok.StatusCode);
        Assert.Equal("\"v2\"",ok.Headers.ETag?.Tag);
        client.DefaultRequestHeaders.IfMatch.Clear();
        client.DefaultRequestHeaders.IfMatch.ParseAdd("\"stale\"");
        Assert.Equal(HttpStatusCode.PreconditionFailed,(await client.PatchAsJsonAsync("/api/v1/me",new {name="Synthetic",email=(string?)null})).StatusCode);
        client.DefaultRequestHeaders.Authorization = new("Bearer","courier-test");
        Assert.Equal(HttpStatusCode.Forbidden,(await client.PatchAsJsonAsync("/api/v1/me",new {name="Synthetic",email=(string?)null})).StatusCode);
    }
    [Fact]
    public async Task AdminDirectoryAndStatusRequireCorrectAudienceAndPermission()
    {
        await using var factory=new Factory();
        using var client=factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized,(await client.GetAsync("/api/v1/admin/customers")).StatusCode);
        client.DefaultRequestHeaders.Authorization=new("Bearer","customer-test");
        Assert.Equal(HttpStatusCode.Unauthorized,(await client.GetAsync("/api/v1/admin/customers")).StatusCode);
        client.DefaultRequestHeaders.Authorization=new("Bearer","admin-test");
        Assert.Equal(HttpStatusCode.Forbidden,(await client.GetAsync("/api/v1/admin/staff")).StatusCode);
        using var list=await client.GetAsync("/api/v1/admin/customers?offset=3&pageSize=2");
        Assert.Equal(HttpStatusCode.OK,list.StatusCode);
        var page=Assert.IsType<AccountPage>(await list.Content.ReadFromJsonAsync<AccountPage>());
        Assert.Equal(3,page.Offset);
        Assert.Equal("+967*****3456",Assert.Single(page.Items).MaskedPhone);
        Assert.Equal(HttpStatusCode.BadRequest,(await client.GetAsync("/api/v1/admin/couriers?pageSize=101")).StatusCode);
        var path="/api/v1/admin/accounts/"+Owner.ToString("D")+"/status";
        Assert.Equal((HttpStatusCode)428,(await client.PatchAsJsonAsync(path,new {status="Blocked"})).StatusCode);
        client.DefaultRequestHeaders.IfMatch.ParseAdd("\"v1\"");
        Assert.Equal(HttpStatusCode.Conflict,(await client.PatchAsJsonAsync(path,new {status="Blocked"})).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,(await client.PatchAsJsonAsync(path,new {status="Blocked",actorId=Guid.NewGuid()})).StatusCode);
    }
    [Fact]
    public async Task PreferencesApiRequiresOwnerAndStrongPrecondition()
    {
        await using var factory=new Factory();
        using var client=factory.CreateClient();
        const string path="/api/v1/me/preferences";
        Assert.Equal(HttpStatusCode.Unauthorized,(await client.GetAsync(path)).StatusCode);
        client.DefaultRequestHeaders.Authorization=new("Bearer","customer-test");
        using var initial=await client.GetAsync(path);
        Assert.Equal(HttpStatusCode.OK,initial.StatusCode);
        Assert.Equal("\"initial\"",initial.Headers.ETag?.Tag);
        var input=new {language="ar",notificationsEnabled=false,reduceMotion=true};
        Assert.Equal((HttpStatusCode)428,(await client.PatchAsJsonAsync(path,input)).StatusCode);
        client.DefaultRequestHeaders.IfMatch.ParseAdd("\"initial\"");
        Assert.Equal(HttpStatusCode.BadRequest,(await client.PatchAsJsonAsync(path,new {language="ar",notificationsEnabled=false,reduceMotion=true,userId=Guid.NewGuid()})).StatusCode);
        using var saved=await client.PatchAsJsonAsync(path,input);
        Assert.Equal(HttpStatusCode.OK,saved.StatusCode);
        Assert.Equal("\"next\"",saved.Headers.ETag?.Tag);
        Assert.Equal(HttpStatusCode.BadRequest,(await client.PatchAsJsonAsync(path,new {language="ar",notificationsEnabled=false,reduceMotion=true,locationEnabled=true})).StatusCode);
        client.DefaultRequestHeaders.IfMatch.Clear();
        client.DefaultRequestHeaders.IfMatch.ParseAdd("\"stale\"");
        Assert.Equal(HttpStatusCode.PreconditionFailed,(await client.PatchAsJsonAsync(path,input)).StatusCode);
    }
    [Fact]
    public async Task CourierOwnProfileIsRestrictedAndMasked()
    {
        await using var factory=new Factory();
        using var client=factory.CreateClient();
        const string path="/api/v1/me/courier";
        Assert.Equal(HttpStatusCode.Unauthorized,(await client.GetAsync(path)).StatusCode);
        client.DefaultRequestHeaders.Authorization=new("Bearer","customer-test");
        Assert.Equal(HttpStatusCode.Forbidden,(await client.GetAsync(path)).StatusCode);
        client.DefaultRequestHeaders.Authorization=new("Bearer","admin-test");
        Assert.Equal(HttpStatusCode.Forbidden,(await client.GetAsync(path)).StatusCode);
        client.DefaultRequestHeaders.Authorization=new("Bearer","courier-test");
        var profile=Assert.IsType<CourierOwnProfile>(await client.GetFromJsonAsync<CourierOwnProfile>(path));
        Assert.Equal("motorcycle",profile.VehicleType);
        Assert.Equal("****23",Assert.Single(profile.Documents).MaskedNumber);
    }
    [Fact]
    public async Task DirectoryDetailUsesAdminAudienceAndMasksFields()
    {
        await using var factory=new Factory();
        using var client=factory.CreateClient();
        var path="/api/v1/admin/staff/"+Owner.ToString("D");
        Assert.Equal(HttpStatusCode.Unauthorized,(await client.GetAsync(path)).StatusCode);
        client.DefaultRequestHeaders.Authorization=new("Bearer","courier-test");
        Assert.Equal(HttpStatusCode.Unauthorized,(await client.GetAsync(path)).StatusCode);
        client.DefaultRequestHeaders.Authorization=new("Bearer","admin-test");
        using var response=await client.GetAsync(path);
        Assert.Equal(HttpStatusCode.OK,response.StatusCode);
        Assert.Equal("\"v1\"",response.Headers.ETag?.Tag);
        var detail=Assert.IsType<AccountDirectoryDetail>(await response.Content.ReadFromJsonAsync<AccountDirectoryDetail>());
        Assert.Equal("+967*****3456",detail.MaskedPhone);
        Assert.Equal("supervisor",Assert.Single(detail.Roles));
        Assert.Equal(HttpStatusCode.NotFound,(await client.GetAsync("/api/v1/admin/customers/"+Guid.NewGuid())).StatusCode);
    }
    [Fact]
    public async Task ReopenReviewRequiresAdminAndVersion()
    {
        await using var factory=new Factory();
        using var client=factory.CreateClient();
        var path="/api/v1/admin/couriers/"+Owner.ToString("D")+"/review/reopen";
        Assert.Equal(HttpStatusCode.Unauthorized,(await client.PatchAsJsonAsync(path,new {reopen=true})).StatusCode);
        client.DefaultRequestHeaders.Authorization=new("Bearer","courier-test");
        Assert.Equal(HttpStatusCode.Unauthorized,(await client.PatchAsJsonAsync(path,new {reopen=true})).StatusCode);
        client.DefaultRequestHeaders.Authorization=new("Bearer","admin-test");
        Assert.Equal((HttpStatusCode)428,(await client.PatchAsJsonAsync(path,new {reopen=true})).StatusCode);
        client.DefaultRequestHeaders.IfMatch.ParseAdd("\"v1\"");
        Assert.Equal(HttpStatusCode.BadRequest,(await client.PatchAsJsonAsync(path,new {reopen=false})).StatusCode);
        using var response=await client.PatchAsJsonAsync(path,new {reopen=true});
        Assert.Equal(HttpStatusCode.OK,response.StatusCode);
        var result=Assert.IsType<CourierReview>(await response.Content.ReadFromJsonAsync<CourierReview>());
        Assert.Equal("Pending",result.ReviewStatus);
        Assert.Equal("Pending",result.AccountStatus);
        Assert.Equal("\"v2\"",response.Headers.ETag?.Tag);
        client.DefaultRequestHeaders.IfMatch.Clear();
        client.DefaultRequestHeaders.IfMatch.ParseAdd("\"stale\"");
        Assert.Equal(HttpStatusCode.PreconditionFailed,(await client.PatchAsJsonAsync(path,new {reopen=true})).StatusCode);
    }
    [Fact]
    public async Task PendingRestorationRequiresAdminAndExplicitConfirmation()
    {
        await using var factory=new Factory();
        using var client=factory.CreateClient();
        var path="/api/v1/admin/couriers/"+Owner.ToString("D")+"/restore-pending";
        Assert.Equal(HttpStatusCode.Unauthorized,(await client.PatchAsJsonAsync(path,new {restore=true})).StatusCode);
        client.DefaultRequestHeaders.Authorization=new("Bearer","courier-test");
        Assert.Equal(HttpStatusCode.Unauthorized,(await client.PatchAsJsonAsync(path,new {restore=true})).StatusCode);
        client.DefaultRequestHeaders.Authorization=new("Bearer","admin-test");
        Assert.Equal((HttpStatusCode)428,(await client.PatchAsJsonAsync(path,new {restore=true})).StatusCode);
        client.DefaultRequestHeaders.IfMatch.ParseAdd("\"v1\"");
        Assert.Equal(HttpStatusCode.BadRequest,(await client.PatchAsJsonAsync(path,new {restore=false})).StatusCode);
        var result=await client.PatchAsJsonAsync(path,new {restore=true});
        Assert.Equal(HttpStatusCode.OK,result.StatusCode);
        Assert.Equal("Pending",(await result.Content.ReadFromJsonAsync<AccountSummary>())!.Status);
        Assert.Equal("\"v2\"",result.Headers.ETag?.Tag);
        client.DefaultRequestHeaders.IfMatch.Clear();
        client.DefaultRequestHeaders.IfMatch.ParseAdd("\"stale\"");
        Assert.Equal(HttpStatusCode.PreconditionFailed,(await client.PatchAsJsonAsync(path,new {restore=true})).StatusCode);
    }
    [Fact]
    public async Task CatalogEndpointsEnforceCustomerAudienceAndValidateFilters()
    {
        await using var factory=new Factory();
        using var client=factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized,(await client.GetAsync("/api/v1/restaurants")).StatusCode);
        client.DefaultRequestHeaders.Authorization=new("Bearer","courier-test");
        Assert.Equal(HttpStatusCode.Unauthorized,(await client.GetAsync("/api/v1/categories")).StatusCode);
        client.DefaultRequestHeaders.Authorization=new("Bearer","admin-test");
        Assert.Equal(HttpStatusCode.Unauthorized,(await client.GetAsync("/api/v1/meals")).StatusCode);
        client.DefaultRequestHeaders.Authorization=new("Bearer","customer-test");
        Assert.Equal(HttpStatusCode.BadRequest,(await client.GetAsync("/api/v1/restaurants?pageSize=101")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,(await client.GetAsync("/api/v1/meals?categoryId=bad")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,(await client.GetAsync("/api/v1/meals?q="+new string('a',101))).StatusCode);
        var restaurants=Assert.IsType<CatalogPage<CustomerRestaurant>>(await client.GetFromJsonAsync<CatalogPage<CustomerRestaurant>>("/api/v1/restaurants?q=%20burger%20&offset=2"));
        Assert.Equal(2,restaurants.Offset);
        Assert.Equal("burger",Assert.Single(restaurants.Items).Name);
        Assert.Equal(HttpStatusCode.OK,(await client.GetAsync("/api/v1/restaurants/"+Owner)).StatusCode);
        Assert.Equal(HttpStatusCode.OK,(await client.GetAsync("/api/v1/categories")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,(await client.GetAsync("/api/v1/restaurants/"+Guid.NewGuid()+"/meals")).StatusCode);
        var meals=Assert.IsType<CatalogPage<CustomerMeal>>(await client.GetFromJsonAsync<CatalogPage<CustomerMeal>>("/api/v1/restaurants/"+Owner+"/meals?q=meal&categoryId="+Owner));
        Assert.Equal(Owner,Assert.Single(meals.Items).CategoryId);
        Assert.Equal(HttpStatusCode.OK,(await client.GetAsync("/api/v1/meals?q=meal")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,(await client.GetAsync("/api/v1/meals/"+Guid.NewGuid())).StatusCode);
        var detail=Assert.IsType<CustomerMealDetail>(await client.GetFromJsonAsync<CustomerMealDetail>("/api/v1/meals/"+Owner));
        Assert.True(detail.CanSelectRequiredOptions);
        Assert.Equal("YER",detail.Meal.Currency);
    }
}
