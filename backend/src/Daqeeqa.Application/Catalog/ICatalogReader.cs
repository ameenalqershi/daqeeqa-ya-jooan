using Daqeeqa.Domain.Catalog;

namespace Daqeeqa.Application.Catalog;

public sealed record CatalogPage<T>(IReadOnlyList<T> Items,int Offset,bool HasMore);
public sealed record RestaurantRead(Guid Id,string Name,string? Address,string Status);
public sealed record CategoryRead(Guid Id,string Name,int SortOrder);
public sealed record MealRead(Guid Id,Guid RestaurantId,Guid CategoryId,string Name,string? Description,long AmountMinor,string Currency,bool IsAvailable,string? ImageKey);
public sealed record MealOptionRead(Guid Id,string Name,long AmountMinor,string Currency,bool IsAvailable);
public sealed record OptionGroupRead(Guid Id,string Name,int MinSelections,int MaxSelections,IReadOnlyList<MealOptionRead> Options);
public sealed record MealDetailRead(MealRead Meal,IReadOnlyList<OptionGroupRead> Groups);
public static class CatalogPaging
{
    public static bool IsValid(int offset,int pageSize)=>offset is >=0 and <=100000 && pageSize is >=1 and <=100;
    public static CatalogPage<T> Slice<T>(IReadOnlyList<T> rows,int offset,int size)
    {
        if(!IsValid(offset,size))throw new ArgumentOutOfRangeException(nameof(size));
        return new(rows.Take(size).ToArray(),offset,rows.Count>size);
    }
}
public interface ICatalogReader
{
    Task<CatalogPage<RestaurantRead>> RestaurantsAsync(int offset,int pageSize,CancellationToken ct);
    Task<CatalogPage<CategoryRead>> CategoriesAsync(int offset,int pageSize,CancellationToken ct);
    Task<CatalogPage<MealRead>> MealsAsync(Guid restaurantId,Guid? categoryId,int offset,int pageSize,CancellationToken ct);
    Task<MealDetailRead?> MealAsync(Guid mealId,CancellationToken ct);
    Task<WeeklyOpeningHours?> HoursAsync(Guid restaurantId,CancellationToken ct);
}
