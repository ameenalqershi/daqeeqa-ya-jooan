using Daqeeqa.Domain.Catalog;

namespace Daqeeqa.Application.Catalog;

public enum CatalogWriteOutcome { Success, Invalid, Forbidden, NotFound, Conflict }
public sealed record CatalogWriteResult<T>(CatalogWriteOutcome Outcome,T? Value=null) where T:class;
public sealed record RestaurantEdit(string Name,string Phone,string Address,string Status,IReadOnlyList<OpeningInterval> Hours);
public sealed record RestaurantAdminView(Guid Id,string Name,string? Phone,string? Address,string Status,string Version,IReadOnlyList<OpeningInterval> Hours);
public sealed record CategoryEdit(string Name,int SortOrder,bool IsActive);
public sealed record CategoryAdminView(Guid Id,string Name,int SortOrder,bool IsActive,string Version);

public interface ICatalogAdministration
{
    Task<CatalogWriteResult<RestaurantAdminView>> GetRestaurantAsync(Guid actorId,Guid id,CancellationToken ct);
    Task<CatalogWriteResult<RestaurantAdminView>> CreateRestaurantAsync(Guid actorId,RestaurantEdit input,string correlationId,CancellationToken ct);
    Task<CatalogWriteResult<RestaurantAdminView>> UpdateRestaurantAsync(Guid actorId,Guid id,RestaurantEdit input,string version,string correlationId,CancellationToken ct);
    Task<CatalogWriteResult<CategoryAdminView>> GetCategoryAsync(Guid actorId,Guid id,CancellationToken ct);
    Task<CatalogWriteResult<CategoryAdminView>> CreateCategoryAsync(Guid actorId,CategoryEdit input,string correlationId,CancellationToken ct);
    Task<CatalogWriteResult<CategoryAdminView>> UpdateCategoryAsync(Guid actorId,Guid id,CategoryEdit input,string version,string correlationId,CancellationToken ct);
}
