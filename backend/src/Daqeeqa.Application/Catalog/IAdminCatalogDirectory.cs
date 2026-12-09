namespace Daqeeqa.Application.Catalog;

public sealed record RestaurantDirectoryItem(Guid Id,string Name,string? Address,string Status,string Version);
public sealed record MealDirectoryItem(Guid Id,Guid RestaurantId,Guid MenuId,Guid CategoryId,string Name,long AmountMinor,string Currency,bool IsAvailable,string Version);

public interface IAdminCatalogDirectory
{
    Task<CatalogWriteResult<CatalogPage<RestaurantDirectoryItem>>> RestaurantsAsync(Guid actor,string? search,int offset,int size,CancellationToken ct);
    Task<CatalogWriteResult<CatalogPage<CategoryAdminView>>> CategoriesAsync(Guid actor,string? search,int offset,int size,CancellationToken ct);
    Task<CatalogWriteResult<CatalogPage<MenuAdminView>>> MenusAsync(Guid actor,Guid restaurantId,string? search,int offset,int size,CancellationToken ct);
    Task<CatalogWriteResult<CatalogPage<MealDirectoryItem>>> MealsAsync(Guid actor,Guid? restaurantId,Guid? categoryId,string? search,int offset,int size,CancellationToken ct);
}
