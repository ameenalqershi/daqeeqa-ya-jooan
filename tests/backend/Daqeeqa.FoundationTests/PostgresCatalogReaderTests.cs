using Daqeeqa.Application.Catalog;
using Daqeeqa.Domain.Catalog;
using Daqeeqa.Infrastructure.Catalog;
using Daqeeqa.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Daqeeqa.FoundationTests;
[Trait("Category","PostgresOtp")]
[Collection("PostgreSQL authentication database")]
public sealed class PostgresCatalogReaderTests
{
    private static DaqeeqaDbContext Db()=>new(new DbContextOptionsBuilder<DaqeeqaDbContext>()
        .UseNpgsql(Environment.GetEnvironmentVariable("DAQEEQA_OTP_TEST_DB")??throw new InvalidOperationException("Disposable test database required.")).Options);

    [Fact]
    public async Task CatalogReadsPersistedAddressHoursMealsAndScopedOptions()
    {
        Guid restaurantId,mealId,categoryId,foreignMealId,hiddenRestaurantId;
        await using(var db=Db())
        {
            await db.Database.MigrateAsync();
            var restaurant=new Restaurant{Name="Synthetic restaurant",Address="Synthetic street",Status="Open",CreatedAt=DateTimeOffset.UtcNow};
            var foreign=new Restaurant{Name="Other synthetic restaurant",Status="Closed",CreatedAt=DateTimeOffset.UtcNow};
            var unpublished=new Restaurant{Name="Synthetic unpublished",Status="Draft",CreatedAt=DateTimeOffset.UtcNow};
            var unpublishedMenu=new Menu{RestaurantId=unpublished.Id,Name="Draft menu",IsActive=true};
            var menu=new Menu{RestaurantId=restaurant.Id,Name="Synthetic menu",IsActive=true};
            var inactive=new Menu{RestaurantId=restaurant.Id,Name="Inactive",IsActive=false};
            var foreignMenu=new Menu{RestaurantId=foreign.Id,Name="Other",IsActive=true};
            var category=new Category{Name="Synthetic active",IsActive=true,SortOrder=1};
            var inactiveCategory=new Category{Name="Synthetic inactive",IsActive=false,SortOrder=2};
            Meal Make(string name,Menu m,Category c,bool available)=>new(){Name=name,MenuId=m.Id,CategoryId=c.Id,AmountMinor=1200,Currency="YER",IsAvailable=available};
            var first=Make("A 50%_meal",menu,category,true);
            var unpublishedMeal=Make("A 50%_meal draft",unpublishedMenu,category,true);
            var second=Make("B",menu,category,false);
            var hidden=Make("Hidden",inactive,category,true);
            var hiddenCategory=Make("Hidden category",menu,inactiveCategory,true);
            var foreignMeal=Make("A 50XXmeal",foreignMenu,category,true);
            var group=new OptionGroup{MealId=first.Id,Name="Synthetic additions",MinSelections=0,MaxSelections=1};
            var foreignGroup=new OptionGroup{MealId=foreignMeal.Id,Name="Foreign additions",MinSelections=0,MaxSelections=1};
            db.AddRange(restaurant,foreign,unpublished,unpublishedMenu,unpublishedMeal,menu,inactive,foreignMenu,category,inactiveCategory,first,second,hidden,hiddenCategory,foreignMeal,group,foreignGroup,
                new MealOption{OptionGroupId=group.Id,Name="Synthetic option",AmountMinor=100,Currency="YER",IsAvailable=true},
                new MealOption{OptionGroupId=foreignGroup.Id,Name="Foreign option",AmountMinor=50,Currency="YER",IsAvailable=true},
                new RestaurantOpeningInterval{RestaurantId=restaurant.Id,Day=DayOfWeek.Saturday,StartMinute=1320,EndMinute=120});
            await db.SaveChangesAsync();
            restaurantId=restaurant.Id;mealId=first.Id;categoryId=category.Id;foreignMealId=foreignMeal.Id;hiddenRestaurantId=unpublished.Id;
        }
        await using(var db=Db())
        {
            var reader=new PostgresCatalogReader(db);
            var restaurants=await reader.RestaurantsAsync(0,100,default);
            Assert.Equal("Synthetic street",Assert.Single(restaurants.Items,r=>r.Id==restaurantId).Address);
            var categories=await reader.CategoriesAsync(0,100,default);
            Assert.Contains(categories.Items,c=>c.Id==categoryId);
            Assert.DoesNotContain(categories.Items,c=>c.Name=="Synthetic inactive");
            var firstPage=await reader.MealsAsync(restaurantId,categoryId,0,1,default);
            Assert.Equal(mealId,Assert.Single(firstPage.Items).Id);
            Assert.True(firstPage.HasMore);
            var secondPage=await reader.MealsAsync(restaurantId,null,1,1,default);
            Assert.False(Assert.Single(secondPage.Items).IsAvailable);
            Assert.False(secondPage.HasMore);
            Assert.DoesNotContain(firstPage.Items,m=>m.Id==foreignMealId);
            var detail=Assert.IsType<MealDetailRead>(await reader.MealAsync(mealId,default));
            Assert.Equal("Synthetic option",Assert.Single(Assert.Single(detail.Groups).Options).Name);
            var schedule=Assert.IsType<WeeklyOpeningHours>(await reader.HoursAsync(restaurantId,default));
            Assert.True(schedule.IsOpen(DayOfWeek.Sunday,119));
            Assert.False(schedule.IsOpen(DayOfWeek.Sunday,120));
            Assert.Null(await reader.HoursAsync(Guid.NewGuid(),default));
            var customer=new PostgresCustomerCatalogReader(db,new FixedClock(),reader);
            var visible=await customer.BrowseRestaurantsAsync("Synthetic",0,100,default);
            Assert.Contains(visible.Items,r=>r.Id==restaurantId&&r.IsOpenNow);
            Assert.DoesNotContain(visible.Items,r=>r.Id==hiddenRestaurantId);
            Assert.Null(await customer.RestaurantAsync(hiddenRestaurantId,default));
            Assert.Null(await customer.BrowseMealsAsync(hiddenRestaurantId,null,"",0,20,default));
            var search=Assert.IsType<CatalogPage<CustomerMeal>>(await customer.BrowseMealsAsync(null,categoryId,"50%_",0,20,default));
            Assert.Equal(mealId,Assert.Single(search.Items).Id);
            Assert.DoesNotContain((await customer.BrowseMealsAsync(null,null,"%",0,20,default))!.Items,m=>m.Id==foreignMealId);
            var customerDetail=Assert.IsType<CustomerMealDetail>(await customer.CustomerMealAsync(mealId,default));
            Assert.True(customerDetail.CanSelectRequiredOptions);
            Assert.Single(Assert.Single(customerDetail.Groups).Options);
            await Assert.ThrowsAsync<ArgumentOutOfRangeException>(()=>reader.RestaurantsAsync(0,101,default));
        }
    }
    private sealed class FixedClock:Daqeeqa.Application.Time.IClock
    {
        public DateTimeOffset UtcNow=>new(2026,12,5,22,0,0,TimeSpan.Zero);
    }
}
