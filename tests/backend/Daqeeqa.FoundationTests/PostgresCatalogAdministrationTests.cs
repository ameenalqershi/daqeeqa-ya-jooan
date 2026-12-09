using Daqeeqa.Application.Catalog;
using Daqeeqa.Application.Identity;
using Daqeeqa.Application.Time;
using Daqeeqa.Domain.Catalog;
using Daqeeqa.Domain.Identity;
using Daqeeqa.Domain.Operations;
using Daqeeqa.Infrastructure.Catalog;
using Daqeeqa.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Daqeeqa.FoundationTests;
[Trait("Category","PostgresOtp")]
[Collection("PostgreSQL authentication database")]
public sealed class PostgresCatalogAdministrationTests
{
    private sealed class Clock:IClock{public DateTimeOffset UtcNow=>DateTimeOffset.UtcNow;}
    // Substitute only the authorization decision; no accounts or credentials created.
    private sealed class Permissions(Guid actor):IStaffPermissionService
    {
        public Task<bool> AllowsAsync(Guid id,StaffPermission permission,CancellationToken ct)
            =>Task.FromResult(id==actor&&permission==StaffPermission.ManageCatalog);
    }
    private static DaqeeqaDbContext Db()=>new(new DbContextOptionsBuilder<DaqeeqaDbContext>()
        .UseNpgsql(Environment.GetEnvironmentVariable("DAQEEQA_OTP_TEST_DB")??throw new InvalidOperationException("Disposable database required.")).Options);

    [Fact]
    public async Task RestaurantScheduleAndCategoryWritesAreAtomicVersionedAndAudited()
    {
        // Audit actor FK references a real synthetic fixture, never a real user.
        Guid actor;
        await using(var db=Db())
        {
            await db.Database.MigrateAsync();
            var user=new User{Phone="+9677"+System.Security.Cryptography.RandomNumberGenerator.GetInt32(100000000).ToString("D8"),Name="Synthetic catalog fixture",Status="Active",CreatedAt=DateTimeOffset.UtcNow};
            db.Add(user);await db.SaveChangesAsync();actor=user.Id;
        }
        var input=new RestaurantEdit("Synthetic catalog administration","777123456","Synthetic address","Closed",[new(DayOfWeek.Saturday,1200,120)]);
        RestaurantAdminView restaurant;CategoryAdminView category;
        PostgresCatalogAdministration Service(DaqeeqaDbContext db)=>new(db,new Clock(),new Permissions(actor));
        await using(var db=Db())
        {
            var svc=Service(db);
            Assert.Equal(CatalogWriteOutcome.Forbidden,(await svc.CreateRestaurantAsync(Guid.NewGuid(),input,"denied-catalog",default)).Outcome);
            restaurant=Assert.IsType<RestaurantAdminView>((await svc.CreateRestaurantAsync(actor,input,"created-catalog",default)).Value);
            category=Assert.IsType<CategoryAdminView>((await svc.CreateCategoryAsync(actor,new("Synthetic category admin",1,true),"category-created",default)).Value);
        }
        var changed=input with{Hours=[new(DayOfWeek.Monday,540,720)],Status="Open"};
        await using(var db=Db())
        {
            var svc=Service(db);
            var update=Assert.IsType<RestaurantAdminView>((await svc.UpdateRestaurantAsync(actor,restaurant.Id,changed,restaurant.Version,"updated-catalog",default)).Value);
            Assert.NotEqual(restaurant.Version,update.Version);
            Assert.Equal("Open",update.Status);
            var edited=Assert.IsType<CategoryAdminView>((await svc.UpdateCategoryAsync(actor,category.Id,new("Synthetic changed category",2,false),category.Version,"category-updated",default)).Value);
            Assert.False(edited.IsActive);
            Assert.NotEqual(category.Version,edited.Version);
        }
        await using(var db=Db())
        {
            var svc=Service(db);
            Assert.Equal(CatalogWriteOutcome.Conflict,(await svc.UpdateRestaurantAsync(actor,restaurant.Id,input,restaurant.Version,"stale-catalog",default)).Outcome);
            Assert.Equal(CatalogWriteOutcome.Conflict,(await svc.UpdateCategoryAsync(actor,category.Id,new("Stale",0,true),category.Version,"stale-category",default)).Outcome);
            var read=Assert.IsType<RestaurantAdminView>((await svc.GetRestaurantAsync(actor,restaurant.Id,default)).Value);
            Assert.Equal(DayOfWeek.Monday,Assert.Single(read.Hours).Day);
            var row=await db.Set<Restaurant>().SingleAsync(x=>x.Id==restaurant.Id);
            Assert.Null(row.Latitude);Assert.Null(row.Longitude);
            Assert.Equal(2,await db.Set<AuditEntry>().CountAsync(x=>x.TargetId==restaurant.Id));
            Assert.Equal(2,await db.Set<AuditEntry>().CountAsync(x=>x.TargetId==category.Id));
            Assert.Equal(CatalogWriteOutcome.Forbidden,(await svc.GetRestaurantAsync(Guid.NewGuid(),restaurant.Id,default)).Outcome);
        }
        MenuAdminView menu;MealAdminView meal;
        PostgresMealAdministration Meals(DaqeeqaDbContext db)=>new(db,new Clock(),new Permissions(actor));
        var create=new MealEdit(category.Id,"Synthetic meal","Description",1500,true,
            [new OptionGroupEdit(null,"Synthetic extras",0,1,[new OptionEdit(null,"Synthetic extra",100,true)])]);
        await using(var db=Db())
        {
            var svc=Meals(db);
            Assert.Equal(CatalogWriteOutcome.Forbidden,(await svc.CreateMenuAsync(Guid.NewGuid(),restaurant.Id,"Synthetic",true,"denied-menu",default)).Outcome);
            menu=Assert.IsType<MenuAdminView>((await svc.CreateMenuAsync(actor,restaurant.Id,"Synthetic menu",true,"menu-created",default)).Value);
            meal=Assert.IsType<MealAdminView>((await svc.CreateMealAsync(actor,menu.Id,create,"meal-created",default)).Value);
            Assert.Equal("YER",meal.Currency);
            Assert.Equal(1500,meal.AmountMinor);
        }
        var group=Assert.Single(meal.Groups);
        var option=Assert.Single(group.Options);
        var edit=create with{Groups=[new OptionGroupEdit(group.Id,group.Name,0,1,[new OptionEdit(option.Id,option.Name,200,false)])]};
        MealAdminView changedMeal;
        await using(var db=Db())
        {
            var svc=Meals(db);
            Assert.Equal(CatalogWriteOutcome.Invalid,(await svc.UpdateMealAsync(actor,meal.Id,create with{Groups=[]},meal.Version,"omitted-options",default)).Outcome);
            changedMeal=Assert.IsType<MealAdminView>((await svc.UpdateMealAsync(actor,meal.Id,edit,meal.Version,"meal-updated",default)).Value);
            Assert.NotEqual(meal.Version,changedMeal.Version);
            var retained=Assert.Single(Assert.Single(changedMeal.Groups).Options);
            Assert.Equal(option.Id,retained.Id);Assert.False(retained.IsAvailable);Assert.Equal(200,retained.AmountMinor);
        }
        await using(var db=Db())
        {
            var svc=Meals(db);
            Assert.Equal(CatalogWriteOutcome.Conflict,(await svc.UpdateMealAsync(actor,meal.Id,edit,meal.Version,"stale-meal",default)).Outcome);
            var reloaded=Assert.IsType<MealAdminView>((await svc.GetMealAsync(actor,meal.Id,default)).Value);
            Assert.Equal(changedMeal.Version,reloaded.Version);
            Assert.Equal(option.Id,Assert.Single(Assert.Single(reloaded.Groups).Options).Id);
            Assert.Equal(2,await db.Set<AuditEntry>().CountAsync(x=>x.TargetId==meal.Id));
            var disabled=Assert.IsType<MenuAdminView>((await svc.UpdateMenuAsync(actor,menu.Id,menu.Name,false,menu.Version,"menu-updated",default)).Value);
            Assert.False(disabled.IsActive);
            Assert.NotEqual(menu.Version,disabled.Version);
            Assert.Equal(CatalogWriteOutcome.Forbidden,(await svc.GetMealAsync(Guid.NewGuid(),meal.Id,default)).Outcome);
        }
        async Task<CatalogWriteResult<MealAdminView>> Compete(long amount,string correlation)
        {
            await using var db=Db();
            return await Meals(db).UpdateMealAsync(actor,meal.Id,edit with{AmountMinor=amount},changedMeal.Version,correlation,default);
        }
        var competing=await Task.WhenAll(Compete(1700,"competing-a"),Compete(1800,"competing-b"));
        var winner=Assert.IsType<MealAdminView>(Assert.Single(competing,x=>x.Outcome==CatalogWriteOutcome.Success).Value);
        Assert.Single(competing,x=>x.Outcome==CatalogWriteOutcome.Conflict);
        await using(var db=Db())
        {
            var reloaded=Assert.IsType<MealAdminView>((await Meals(db).GetMealAsync(actor,meal.Id,default)).Value);
            Assert.Equal(winner.AmountMinor,reloaded.AmountMinor);
            Assert.Equal(winner.Version,reloaded.Version);
            Assert.Equal(3,await db.Set<AuditEntry>().CountAsync(x=>x.TargetId==meal.Id));
        }
    }
}
