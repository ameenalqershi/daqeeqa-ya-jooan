using System.Security.Claims;
using Daqeeqa.Application.Catalog;

namespace Daqeeqa.Api.Catalog;

public sealed record AdminOpeningIntervalResponse(int Day,int StartMinute,int EndMinute);
public sealed record AdminRestaurantResponse(Guid Id,string Name,string? Phone,string? Address,string Status,string Version,IReadOnlyList<AdminOpeningIntervalResponse> Hours);

public static class AdminCatalogEndpoints
{
    public static void MapAdminCatalog(this WebApplication app)
    {
        var group=app.MapGroup("/api/v1/admin").RequireAuthorization("admin");

        group.MapGet("/restaurants",(HttpContext ctx,IAdminCatalogDirectory service,CancellationToken ct,string q="",int offset=0,int pageSize=50)
            =>List(ctx,q,offset,pageSize,(actor,term)=>service.RestaurantsAsync(actor,term,offset,pageSize,ct)))
            .WithName("listAdminRestaurants");
        group.MapGet("/categories",(HttpContext ctx,IAdminCatalogDirectory service,CancellationToken ct,string q="",int offset=0,int pageSize=50)
            =>List(ctx,q,offset,pageSize,(actor,term)=>service.CategoriesAsync(actor,term,offset,pageSize,ct)))
            .WithName("listAdminCategories");
        group.MapGet("/restaurants/{id:guid}/menus",(Guid id,HttpContext ctx,IAdminCatalogDirectory service,CancellationToken ct,string q="",int offset=0,int pageSize=50)
            =>id==Guid.Empty?Task.FromResult<IResult>(Results.BadRequest()):
                List(ctx,q,offset,pageSize,(actor,term)=>service.MenusAsync(actor,id,term,offset,pageSize,ct)))
            .WithName("listAdminRestaurantMenus");
        group.MapGet("/meals",async (HttpContext ctx,IAdminCatalogDirectory service,CancellationToken ct,string q="",string restaurantId="",string categoryId="",int offset=0,int pageSize=50)=>
        {
            if(!TryOptionalId(restaurantId,out var restaurant)||!TryOptionalId(categoryId,out var category))
                return Results.BadRequest();
            return await List(ctx,q,offset,pageSize,(actor,term)=>service.MealsAsync(actor,restaurant,category,term,offset,pageSize,ct));
        }).WithName("listAdminMeals");
        group.MapGet("/restaurants/{id:guid}",(Guid id,HttpContext ctx,ICatalogAdministration service,CancellationToken ct)
            =>Detail(ctx,id,actor=>service.GetRestaurantAsync(actor,id,ct),value=>value.Version,
                value=>new AdminRestaurantResponse(value.Id,value.Name,value.Phone,value.Address,value.Status,value.Version,
                    value.Hours.Select(h=>new AdminOpeningIntervalResponse((int)h.Day,h.StartMinute,h.EndMinute)).ToArray())))
            .WithName("getAdminRestaurant");
        group.MapGet("/categories/{id:guid}",(Guid id,HttpContext ctx,ICatalogAdministration service,CancellationToken ct)
            =>Detail(ctx,id,actor=>service.GetCategoryAsync(actor,id,ct),value=>value.Version))
            .WithName("getAdminCategory");
        group.MapGet("/menus/{id:guid}",(Guid id,HttpContext ctx,IMealAdministration service,CancellationToken ct)
            =>Detail(ctx,id,actor=>service.GetMenuAsync(actor,id,ct),value=>value.Version))
            .WithName("getAdminMenu");
        group.MapGet("/meals/{id:guid}",(Guid id,HttpContext ctx,IMealAdministration service,CancellationToken ct)
            =>Detail(ctx,id,actor=>service.GetMealAsync(actor,id,ct),value=>value.Version))
            .WithName("getAdminMeal");
    }

    private static bool TryOptionalId(string raw,out Guid? value)
    {
        value=null;
        if(raw.Length==0)return true;
        if(!Guid.TryParseExact(raw,"D",out var id)||id==Guid.Empty)return false;
        value=id;return true;
    }

    private static async Task<IResult> List<T>(HttpContext ctx,string search,int offset,int size,
        Func<Guid,string,Task<CatalogWriteResult<CatalogPage<T>>>> read)
    {
        if(!Guid.TryParse(ctx.User.FindFirstValue(ClaimTypes.NameIdentifier),out var actor))return Results.Unauthorized();
        if(!CatalogSearch.TryNormalize(search,out var term)||!CatalogPaging.IsValid(offset,size))return Results.BadRequest();
        var result=await read(actor,term);
        return result is {Outcome:CatalogWriteOutcome.Success,Value:{ } page}?Results.Ok(page):Error(result.Outcome);
    }

    private static async Task<IResult> Detail<T>(HttpContext ctx,Guid id,Func<Guid,Task<CatalogWriteResult<T>>> read,Func<T,string> version,Func<T,object>? project=null) where T:class
    {
        if(!Guid.TryParse(ctx.User.FindFirstValue(ClaimTypes.NameIdentifier),out var actor))return Results.Unauthorized();
        if(id==Guid.Empty)return Results.BadRequest();
        var result=await read(actor);
        if(result is not {Outcome:CatalogWriteOutcome.Success,Value:{ } value})return Error(result.Outcome);
        ctx.Response.Headers.ETag=string.Concat('"',version(value),'"');
        return Results.Ok(project is null?value:project(value));
    }

    private static IResult Error(CatalogWriteOutcome outcome)=>outcome switch
    {
        CatalogWriteOutcome.Invalid=>Results.BadRequest(),
        CatalogWriteOutcome.Forbidden=>Results.StatusCode(403),
        CatalogWriteOutcome.NotFound=>Results.NotFound(),
        CatalogWriteOutcome.Conflict=>Results.StatusCode(412),
        _=>Results.StatusCode(500)
    };
}
