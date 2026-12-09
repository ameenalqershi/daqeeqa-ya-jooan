using System.Globalization;
using Daqeeqa.Application.Catalog;
using Daqeeqa.Application.Identity;
using Daqeeqa.Domain.Catalog;
using Daqeeqa.Domain.Identity;
using Daqeeqa.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Daqeeqa.Infrastructure.Catalog;

// Administrative projections intentionally include inactive entities. No storage keys or contact data in lists.
public sealed class PostgresAdminCatalogDirectory(DaqeeqaDbContext db,IStaffPermissionService permissions):IAdminCatalogDirectory
{
    private static string Version(uint value)=>Convert.ToBase64String(System.Text.Encoding.ASCII.GetBytes(value.ToString(CultureInfo.InvariantCulture)));
    private static bool Validate(string? search,int offset,int size,out string term)
        =>CatalogSearch.TryNormalize(search,out term)&&CatalogPaging.IsValid(offset,size);
    private Task<bool> Allowed(Guid actor,CancellationToken ct)=>permissions.AllowsAsync(actor,StaffPermission.ManageCatalog,ct);

    private sealed record RestaurantRow(Guid Id,string Name,string? Address,string Status,uint Version);
    private sealed record CategoryRow(Guid Id,string Name,int SortOrder,bool IsActive,uint Version);
    private sealed record MenuRow(Guid Id,Guid RestaurantId,string Name,bool IsActive,uint Version);
    internal sealed record MealRow(Guid Id,Guid RestaurantId,Guid MenuId,Guid CategoryId,string Name,long AmountMinor,string Currency,bool IsAvailable,uint Version);

    public async Task<CatalogWriteResult<CatalogPage<RestaurantDirectoryItem>>> RestaurantsAsync(Guid actor,string? search,int offset,int size,CancellationToken ct)
    {
        if(!Validate(search,offset,size,out var term))return new(CatalogWriteOutcome.Invalid);
        await using var tx=await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.RepeatableRead,ct);
        if(!await Allowed(actor,ct))return new(CatalogWriteOutcome.Forbidden);
        var query=db.Set<Restaurant>().AsNoTracking();
        if(term.Length>0){var pattern=CatalogSearch.LikePattern(term);query=query.Where(x=>EF.Functions.ILike(x.Name,pattern,"\\"));}
        var rows=await query.OrderBy(x=>x.Name).ThenBy(x=>x.Id).Skip(offset).Take(size+1)
            .Select(x=>new RestaurantRow(x.Id,x.Name,x.Address,x.Status,x.Version)).ToListAsync(ct);
        var page=CatalogPaging.Slice(rows.Select(x=>new RestaurantDirectoryItem(x.Id,x.Name,x.Address,x.Status,Version(x.Version))).ToArray(),offset,size);
        await tx.CommitAsync(ct);return new(CatalogWriteOutcome.Success,page);
    }

    public async Task<CatalogWriteResult<CatalogPage<CategoryAdminView>>> CategoriesAsync(Guid actor,string? search,int offset,int size,CancellationToken ct)
    {
        if(!Validate(search,offset,size,out var term))return new(CatalogWriteOutcome.Invalid);
        await using var tx=await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.RepeatableRead,ct);
        if(!await Allowed(actor,ct))return new(CatalogWriteOutcome.Forbidden);
        var query=db.Set<Category>().AsNoTracking();
        if(term.Length>0){var pattern=CatalogSearch.LikePattern(term);query=query.Where(x=>EF.Functions.ILike(x.Name,pattern,"\\"));}
        var rows=await query.OrderBy(x=>x.SortOrder).ThenBy(x=>x.Id).Skip(offset).Take(size+1)
            .Select(x=>new CategoryRow(x.Id,x.Name,x.SortOrder,x.IsActive,x.Version)).ToListAsync(ct);
        var page=CatalogPaging.Slice(rows.Select(x=>new CategoryAdminView(x.Id,x.Name,x.SortOrder,x.IsActive,Version(x.Version))).ToArray(),offset,size);
        await tx.CommitAsync(ct);return new(CatalogWriteOutcome.Success,page);
    }

    public async Task<CatalogWriteResult<CatalogPage<MenuAdminView>>> MenusAsync(Guid actor,Guid restaurantId,string? search,int offset,int size,CancellationToken ct)
    {
        if(restaurantId==Guid.Empty||!Validate(search,offset,size,out var term))return new(CatalogWriteOutcome.Invalid);
        await using var tx=await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.RepeatableRead,ct);
        if(!await Allowed(actor,ct))return new(CatalogWriteOutcome.Forbidden);
        if(!await db.Set<Restaurant>().AnyAsync(x=>x.Id==restaurantId,ct))return new(CatalogWriteOutcome.NotFound);
        var query=db.Set<Menu>().AsNoTracking().Where(x=>x.RestaurantId==restaurantId);
        if(term.Length>0){var pattern=CatalogSearch.LikePattern(term);query=query.Where(x=>EF.Functions.ILike(x.Name,pattern,"\\"));}
        var rows=await query.OrderBy(x=>x.Name).ThenBy(x=>x.Id).Skip(offset).Take(size+1)
            .Select(x=>new MenuRow(x.Id,x.RestaurantId,x.Name,x.IsActive,x.Version)).ToListAsync(ct);
        var page=CatalogPaging.Slice(rows.Select(x=>new MenuAdminView(x.Id,x.RestaurantId,x.Name,x.IsActive,Version(x.Version))).ToArray(),offset,size);
        await tx.CommitAsync(ct);return new(CatalogWriteOutcome.Success,page);
    }

    internal IQueryable<MealRow> MealQuery(Guid? restaurantId,Guid? categoryId,string term,int offset,int size)
    {
        var query=from m in db.Set<Meal>().AsNoTracking()
                  join menu in db.Set<Menu>().AsNoTracking() on m.MenuId equals menu.Id
                  select new {Meal=m,menu.RestaurantId};
        if(restaurantId.HasValue)query=query.Where(x=>x.RestaurantId==restaurantId.Value);
        if(categoryId.HasValue)query=query.Where(x=>x.Meal.CategoryId==categoryId.Value);
        if(term.Length>0){var pattern=CatalogSearch.LikePattern(term);query=query.Where(x=>EF.Functions.ILike(x.Meal.Name,pattern,"\\"));}
        return query.OrderBy(x=>x.Meal.Name).ThenBy(x=>x.Meal.Id).Skip(offset).Take(size+1)
            .Select(x=>new MealRow(x.Meal.Id,x.RestaurantId,x.Meal.MenuId,x.Meal.CategoryId,x.Meal.Name,x.Meal.AmountMinor,x.Meal.Currency,x.Meal.IsAvailable,x.Meal.Version));
    }

    public async Task<CatalogWriteResult<CatalogPage<MealDirectoryItem>>> MealsAsync(Guid actor,Guid? restaurantId,Guid? categoryId,string? search,int offset,int size,CancellationToken ct)
    {
        if(restaurantId==Guid.Empty||categoryId==Guid.Empty||!Validate(search,offset,size,out var term))return new(CatalogWriteOutcome.Invalid);
        await using var tx=await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.RepeatableRead,ct);
        if(!await Allowed(actor,ct))return new(CatalogWriteOutcome.Forbidden);
        if(restaurantId.HasValue&&!await db.Set<Restaurant>().AnyAsync(x=>x.Id==restaurantId.Value,ct))return new(CatalogWriteOutcome.NotFound);
        if(categoryId.HasValue&&!await db.Set<Category>().AnyAsync(x=>x.Id==categoryId.Value,ct))return new(CatalogWriteOutcome.NotFound);
        var rows=await MealQuery(restaurantId,categoryId,term,offset,size).ToListAsync(ct);
        var page=CatalogPaging.Slice(rows.Select(x=>new MealDirectoryItem(x.Id,x.RestaurantId,x.MenuId,x.CategoryId,x.Name,x.AmountMinor,x.Currency,x.IsAvailable,Version(x.Version))).ToArray(),offset,size);
        await tx.CommitAsync(ct);return new(CatalogWriteOutcome.Success,page);
    }
}
