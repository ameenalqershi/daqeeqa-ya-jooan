using Daqeeqa.Application.Catalog;
using Daqeeqa.Application.Time;
using Daqeeqa.Domain.Catalog;
using Daqeeqa.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Daqeeqa.Infrastructure.Catalog;

public sealed class PostgresCustomerCatalogReader(DaqeeqaDbContext db,IClock clock,ICatalogReader internalReader):ICustomerCatalogReader
{
    private static readonly TimeZoneInfo LocalZone=TimeZoneInfo.FindSystemTimeZoneById("Asia/Aden");
    private IQueryable<Restaurant> VisibleRestaurants()=>db.Set<Restaurant>().AsNoTracking().Where(r=>r.Status=="Open"||r.Status=="Closed");

    private static void Check(string term,int offset,int size)
    {
        if(!CatalogPaging.IsValid(offset,size)||!CatalogSearch.TryNormalize(term,out _))
            throw new ArgumentOutOfRangeException(nameof(size));
    }

    private async Task<CustomerRestaurant[]> RestaurantViews(IReadOnlyList<Restaurant> rows,CancellationToken ct)
    {
        var ids=rows.Select(r=>r.Id).ToArray();
        var hours=await db.Set<RestaurantOpeningInterval>().AsNoTracking().Where(h=>ids.Contains(h.RestaurantId)).ToListAsync(ct);
        var byRestaurant=hours.ToLookup(h=>h.RestaurantId);
        var local=TimeZoneInfo.ConvertTime(clock.UtcNow,LocalZone);
        return rows.Select(r=>
        {
            var valid=WeeklyOpeningHours.TryCreate(byRestaurant[r.Id].Select(h=>new OpeningInterval(h.Day,h.StartMinute,h.EndMinute)),out var schedule);
            var open=r.Status=="Open"&&valid&&schedule!.IsOpen(local.DayOfWeek,local.Hour*60+local.Minute);
            return new CustomerRestaurant(r.Id,r.Name,r.Address,open);
        }).ToArray();
    }

    public async Task<CatalogPage<CustomerRestaurant>> BrowseRestaurantsAsync(string term,int offset,int pageSize,CancellationToken ct)
    {
        Check(term,offset,pageSize);
        await using var tx=await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.RepeatableRead,ct);
        var query=VisibleRestaurants();
        if(term.Length>0)
        {
            var pattern=CatalogSearch.LikePattern(term);
            query=query.Where(r=>EF.Functions.ILike(r.Name,pattern,"\\"));
        }
        var rows=await query.OrderBy(r=>r.Name).ThenBy(r=>r.Id).Skip(offset).Take(pageSize+1).ToListAsync(ct);
        var page=CatalogPaging.Slice(rows,offset,pageSize);
        var result=new CatalogPage<CustomerRestaurant>(await RestaurantViews(page.Items,ct),offset,page.HasMore);
        await tx.CommitAsync(ct);
        return result;
    }

    public async Task<CustomerRestaurant?> RestaurantAsync(Guid id,CancellationToken ct)
    {
        await using var tx=await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.RepeatableRead,ct);
        var row=await VisibleRestaurants().SingleOrDefaultAsync(r=>r.Id==id,ct);
        if(row is null)return null;
        var view=(await RestaurantViews([row],ct)).Single();
        await tx.CommitAsync(ct);
        return view;
    }

    public Task<CatalogPage<CategoryRead>> CategoriesAsync(int offset,int pageSize,CancellationToken ct)
        =>internalReader.CategoriesAsync(offset,pageSize,ct);

    private sealed record MealRow
    {
        public required Meal Meal {get;init;}
        public Guid RestaurantId {get;init;}
    }

    private IQueryable<MealRow> VisibleMeals()=>
        from m in db.Set<Meal>().AsNoTracking()
        join menu in db.Set<Menu>() on m.MenuId equals menu.Id
        join category in db.Set<Category>() on m.CategoryId equals category.Id
        join restaurant in VisibleRestaurants() on menu.RestaurantId equals restaurant.Id
        where menu.IsActive&&category.IsActive&&m.Currency=="YER"
        select new MealRow{Meal=m,RestaurantId=restaurant.Id};

    private static IQueryable<CustomerMeal> Project(IQueryable<MealRow> rows)=>rows.Select(r=>new CustomerMeal(
        r.Meal.Id,r.RestaurantId,r.Meal.CategoryId,r.Meal.Name,r.Meal.Description,r.Meal.AmountMinor,r.Meal.Currency,r.Meal.IsAvailable));

    internal IQueryable<CustomerMeal> SearchQuery(Guid? restaurantId,Guid? categoryId,string term,int offset,int size)
    {
        Check(term,offset,size);
        var rows=VisibleMeals();
        if(restaurantId.HasValue)rows=rows.Where(r=>r.RestaurantId==restaurantId.Value);
        if(categoryId.HasValue)rows=rows.Where(r=>r.Meal.CategoryId==categoryId.Value);
        if(term.Length>0)
        {
            var pattern=CatalogSearch.LikePattern(term);
            rows=rows.Where(r=>EF.Functions.ILike(r.Meal.Name,pattern,"\\"));
        }
        return Project(rows.OrderBy(r=>r.Meal.Name).ThenBy(r=>r.Meal.Id).Skip(offset).Take(size+1));
    }

    public async Task<CatalogPage<CustomerMeal>?> BrowseMealsAsync(Guid? restaurantId,Guid? categoryId,string term,int offset,int pageSize,CancellationToken ct)
    {
        Check(term,offset,pageSize);
        await using var tx=await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.RepeatableRead,ct);
        if(restaurantId.HasValue&&!await VisibleRestaurants().AnyAsync(r=>r.Id==restaurantId.Value,ct))return null;
        var rows=await SearchQuery(restaurantId,categoryId,term,offset,pageSize).ToListAsync(ct);
        await tx.CommitAsync(ct);
        return CatalogPaging.Slice(rows,offset,pageSize);
    }

    public async Task<CustomerMealDetail?> CustomerMealAsync(Guid mealId,CancellationToken ct)
    {
        await using var tx=await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.RepeatableRead,ct);
        var meal=await Project(VisibleMeals().Where(r=>r.Meal.Id==mealId)).SingleOrDefaultAsync(ct);
        if(meal is null)return null;
        // Bound reads; reject inconsistent or oversized legacy catalogs rather than silently truncate choices.
        var groups=await db.Set<OptionGroup>().AsNoTracking().Where(g=>g.MealId==mealId).OrderBy(g=>g.Id).Take(21).ToListAsync(ct);
        if(groups.Count>20)return null;
        var ids=groups.Select(g=>g.Id).ToArray();
        var options=await db.Set<MealOption>().AsNoTracking().Where(o=>ids.Contains(o.OptionGroupId))
            .OrderBy(o=>o.Id).Take(401).ToListAsync(ct);
        if(options.Count>400||options.Any(o=>o.Currency!=meal.Currency))return null;
        var lookup=options.ToLookup(o=>o.OptionGroupId);
        if(groups.Any(g=>g.MinSelections<0||g.MaxSelections<g.MinSelections||lookup[g.Id].Count()>20))return null;
        var choices=groups.Select(g=>new OptionGroupRead(g.Id,g.Name,g.MinSelections,g.MaxSelections,
            lookup[g.Id].Select(o=>new MealOptionRead(o.Id,o.Name,o.AmountMinor,o.Currency,o.IsAvailable)).ToArray())).ToArray();
        var result=new CustomerMealDetail(meal,choices,choices.All(g=>g.Options.Count(o=>o.IsAvailable)>=g.MinSelections));
        await tx.CommitAsync(ct);
        return result;
    }
}
