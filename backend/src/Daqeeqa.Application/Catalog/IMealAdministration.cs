using Daqeeqa.Domain.Catalog;

namespace Daqeeqa.Application.Catalog;

public sealed record MenuAdminView(Guid Id,Guid RestaurantId,string Name,bool IsActive,string Version);
public sealed record MealAdminView(Guid Id,Guid MenuId,Guid CategoryId,string Name,string? Description,long AmountMinor,string Currency,
    bool IsAvailable,string Version,IReadOnlyList<OptionGroupRead> Groups);
public interface IMealAdministration
{
    Task<CatalogWriteResult<MenuAdminView>> CreateMenuAsync(Guid actor,Guid restaurantId,string name,bool active,string correlationId,CancellationToken ct);
    Task<CatalogWriteResult<MenuAdminView>> UpdateMenuAsync(Guid actor,Guid id,string name,bool active,string version,string correlationId,CancellationToken ct);
    Task<CatalogWriteResult<MenuAdminView>> GetMenuAsync(Guid actor,Guid id,CancellationToken ct);
    Task<CatalogWriteResult<MealAdminView>> CreateMealAsync(Guid actor,Guid menuId,MealEdit edit,string correlationId,CancellationToken ct);
    Task<CatalogWriteResult<MealAdminView>> UpdateMealAsync(Guid actor,Guid id,MealEdit edit,string version,string correlationId,CancellationToken ct);
    Task<CatalogWriteResult<MealAdminView>> GetMealAsync(Guid actor,Guid id,CancellationToken ct);
}
