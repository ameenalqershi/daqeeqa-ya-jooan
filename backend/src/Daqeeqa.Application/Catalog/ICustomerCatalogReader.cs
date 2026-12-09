namespace Daqeeqa.Application.Catalog;

public sealed record CustomerRestaurant(Guid Id,string Name,string? Address,bool IsOpenNow);
public sealed record CustomerMeal(Guid Id,Guid RestaurantId,Guid CategoryId,string Name,string? Description,long AmountMinor,string Currency,bool IsAvailable);
public sealed record CustomerMealDetail(CustomerMeal Meal,IReadOnlyList<OptionGroupRead> Groups,bool CanSelectRequiredOptions);

public static class CatalogSearch
{
    public static bool TryNormalize(string? value,out string term)
    {
        term=value?.Trim()??"";
        return term.Length<=100 && (value is null||!value.Any(char.IsControl));
    }

    // Escape literal wildcard characters, so user search text is never a pattern.
    public static string LikePattern(string term)=>"%"+term.Replace("\\","\\\\").Replace("%","\\%").Replace("_","\\_")+"%";
}

public interface ICustomerCatalogReader
{
    Task<CatalogPage<CustomerRestaurant>> BrowseRestaurantsAsync(string term,int offset,int pageSize,CancellationToken ct);
    Task<CustomerRestaurant?> RestaurantAsync(Guid id,CancellationToken ct);
    Task<CatalogPage<CategoryRead>> CategoriesAsync(int offset,int pageSize,CancellationToken ct);
    Task<CatalogPage<CustomerMeal>?> BrowseMealsAsync(Guid? restaurantId,Guid? categoryId,string term,int offset,int pageSize,CancellationToken ct);
    Task<CustomerMealDetail?> CustomerMealAsync(Guid mealId,CancellationToken ct);
}
