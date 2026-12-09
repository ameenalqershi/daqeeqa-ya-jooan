using Daqeeqa.Application.Catalog;
using Daqeeqa.Domain.Catalog;
using Daqeeqa.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Daqeeqa.Infrastructure.Catalog;

// Internal read model; not a public authorization or order-eligibility policy.
public sealed class PostgresCatalogReader(DaqeeqaDbContext db):ICatalogReader
{
    private static void Check(int offset,int size)
    {
        if(!CatalogPaging.IsValid(offset,size))throw new ArgumentOutOfRangeException(nameof(size));
    }

    public async Task<CatalogPage<RestaurantRead>> RestaurantsAsync(int offset,int pageSize,CancellationToken ct)
    {
        Check(offset,pageSize);
        var rows=await db.Set<Restaurant>().AsNoTracking().OrderBy(r=>r.Name).ThenBy(r=>r.Id)
            .Skip(offset).Take(pageSize+1).Select(r=>new RestaurantRead(r.Id,r.Name,r.Address,r.Status)).ToListAsync(ct);
        return CatalogPaging.Slice(rows,offset,pageSize);
    }

    public async Task<CatalogPage<CategoryRead>> CategoriesAsync(int offset,int pageSize,CancellationToken ct)
    {
        Check(offset,pageSize);
        var rows=await db.Set<Category>().AsNoTracking().Where(c=>c.IsActive).OrderBy(c=>c.SortOrder).ThenBy(c=>c.Id)
            .Skip(offset).Take(pageSize+1).Select(c=>new CategoryRead(c.Id,c.Name,c.SortOrder)).ToListAsync(ct);
        return CatalogPaging.Slice(rows,offset,pageSize);
    }

    private IQueryable<MealRead> Meals() =>
        from meal in db.Set<Meal>().AsNoTracking()
        join menu in db.Set<Menu>() on meal.MenuId equals menu.Id
        join category in db.Set<Category>() on meal.CategoryId equals category.Id
        where menu.IsActive&&category.IsActive
        select new MealRead(meal.Id,menu.RestaurantId,meal.CategoryId,meal.Name,meal.Description,
            meal.AmountMinor,meal.Currency,meal.IsAvailable,meal.ImageKey);

    public async Task<CatalogPage<MealRead>> MealsAsync(Guid restaurantId,Guid? categoryId,int offset,int pageSize,CancellationToken ct)
    {
        Check(offset,pageSize);
        var rows=await Meals().Where(m=>m.RestaurantId==restaurantId&&(!categoryId.HasValue||m.CategoryId==categoryId))
            .OrderBy(m=>m.Name).ThenBy(m=>m.Id).Skip(offset).Take(pageSize+1).ToListAsync(ct);
        return CatalogPaging.Slice(rows,offset,pageSize);
    }

    public async Task<MealDetailRead?> MealAsync(Guid mealId,CancellationToken ct)
    {
        await using var tx=await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.RepeatableRead,ct);
        var meal=await Meals().SingleOrDefaultAsync(m=>m.Id==mealId,ct);
        if(meal is null)return null;
        var groups=await db.Set<OptionGroup>().AsNoTracking().Where(g=>g.MealId==mealId).OrderBy(g=>g.Id).ToListAsync(ct);
        var ids=groups.Select(g=>g.Id).ToArray();
        var options=await db.Set<MealOption>().AsNoTracking().Where(o=>ids.Contains(o.OptionGroupId)).OrderBy(o=>o.Id).ToListAsync(ct);
        var lookup=options.ToLookup(o=>o.OptionGroupId);
        var result=new MealDetailRead(meal,groups.Select(g=>new OptionGroupRead(g.Id,g.Name,g.MinSelections,g.MaxSelections,
            lookup[g.Id].Select(o=>new MealOptionRead(o.Id,o.Name,o.AmountMinor,o.Currency,o.IsAvailable)).ToArray())).ToArray());
        await tx.CommitAsync(ct);
        return result;
    }

    public async Task<WeeklyOpeningHours?> HoursAsync(Guid restaurantId,CancellationToken ct)
    {
        await using var tx=await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.RepeatableRead,ct);
        if(!await db.Set<Restaurant>().AnyAsync(r=>r.Id==restaurantId,ct))return null;
        var rows=await db.Set<RestaurantOpeningInterval>().AsNoTracking().Where(h=>h.RestaurantId==restaurantId)
            .Select(h=>new OpeningInterval(h.Day,h.StartMinute,h.EndMinute)).ToListAsync(ct);
        // Invalid persisted schedules fail closed, never interpreted as always open.
        if(!WeeklyOpeningHours.TryCreate(rows,out var hours))return null;
        await tx.CommitAsync(ct);
        return hours;
    }
}
