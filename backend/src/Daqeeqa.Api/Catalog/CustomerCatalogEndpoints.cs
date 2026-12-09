using Daqeeqa.Application.Catalog;

namespace Daqeeqa.Api.Catalog;

public static class CustomerCatalogEndpoints
{
    public static void MapCustomerCatalog(this WebApplication app)
    {
        var group=app.MapGroup("/api/v1").RequireAuthorization("customer");
        group.MapGet("/restaurants",async (ICustomerCatalogReader reader,CancellationToken ct,string q="",int offset=0,int pageSize=50)=>
        {
            if(!Valid(q,offset,pageSize,out var term))return Results.BadRequest();
            return Results.Ok(await reader.BrowseRestaurantsAsync(term,offset,pageSize,ct));
        }).WithName("listRestaurants");
        group.MapGet("/restaurants/{id:guid}",async (Guid id,ICustomerCatalogReader reader,CancellationToken ct)=>
        {
            var result=await reader.RestaurantAsync(id,ct);
            return result is null?Results.NotFound():Results.Ok(result);
        }).WithName("getRestaurant");
        group.MapGet("/categories",async (ICustomerCatalogReader reader,CancellationToken ct,int offset=0,int pageSize=50)=>
        {
            if(!CatalogPaging.IsValid(offset,pageSize))return Results.BadRequest();
            return Results.Ok(await reader.CategoriesAsync(offset,pageSize,ct));
        }).WithName("listCategories");
        group.MapGet("/restaurants/{id:guid}/meals",(Guid id,ICustomerCatalogReader reader,CancellationToken ct,string q="",string categoryId="",int offset=0,int pageSize=50)
            =>Meals(id,reader,ct,q,categoryId,offset,pageSize)).WithName("listRestaurantMeals");
        group.MapGet("/meals",(ICustomerCatalogReader reader,CancellationToken ct,string q="",string categoryId="",int offset=0,int pageSize=50)
            =>Meals(null,reader,ct,q,categoryId,offset,pageSize)).WithName("searchMeals");
        group.MapGet("/meals/{id:guid}",async (Guid id,ICustomerCatalogReader reader,CancellationToken ct)=>
        {
            var result=await reader.CustomerMealAsync(id,ct);
            return result is null?Results.NotFound():Results.Ok(result);
        }).WithName("getMeal");
    }

    private static bool Valid(string q,int offset,int pageSize,out string term)
        =>CatalogSearch.TryNormalize(q,out term)&&CatalogPaging.IsValid(offset,pageSize);

    private static async Task<IResult> Meals(Guid? restaurantId,ICustomerCatalogReader reader,CancellationToken ct,
        string q,string categoryId,int offset,int pageSize)
    {
        if(!Valid(q,offset,pageSize,out var term))return Results.BadRequest();
        Guid? category=null;
        if(categoryId.Length>0)
        {
            if(!Guid.TryParseExact(categoryId,"D",out var id)||id==Guid.Empty)return Results.BadRequest();
            category=id;
        }
        var page=await reader.BrowseMealsAsync(restaurantId,category,term,offset,pageSize,ct);
        return page is null?Results.NotFound():Results.Ok(page);
    }
}
