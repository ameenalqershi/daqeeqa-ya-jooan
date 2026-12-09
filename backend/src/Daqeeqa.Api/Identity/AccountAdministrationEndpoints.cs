using System.Security.Claims;
using System.Text.Json.Serialization;
using Daqeeqa.Application.Identity;

namespace Daqeeqa.Api.Identity;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record SetAccountStatusRequest([property:JsonRequired] string Status);

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record RestorePendingCourierRequest([property:JsonRequired]bool Restore);

public static class AccountAdministrationEndpoints
{
    public static void MapAccountAdministration(this WebApplication app)
    {
        var group=app.MapGroup("/api/v1/admin").RequireAuthorization("admin");
        group.MapGet("/staff",(HttpContext ctx,IAccountAdministration service,CancellationToken ct,int offset=0,int pageSize=50)
            => List(ctx,service,AccountGroup.Staff,offset,pageSize,ct)).WithName("listStaffAccounts");
        group.MapGet("/customers",(HttpContext ctx,IAccountAdministration service,CancellationToken ct,int offset=0,int pageSize=50)
            => List(ctx,service,AccountGroup.Customers,offset,pageSize,ct)).WithName("listCustomerAccounts");
        group.MapGet("/couriers",(HttpContext ctx,IAccountAdministration service,CancellationToken ct,int offset=0,int pageSize=50)
            => List(ctx,service,AccountGroup.Couriers,offset,pageSize,ct)).WithName("listCourierAccounts");
        group.MapGet("/staff/roles",async (HttpContext ctx,IStaffRoleDirectory service,CancellationToken ct,int offset=0,int pageSize=50)=>
        {
            if(!Guid.TryParse(ctx.User.FindFirstValue(ClaimTypes.NameIdentifier),out var actor))return Results.Unauthorized();
            if(offset is <0 or >100000||pageSize is <1 or >100)return Results.BadRequest();
            var result=await service.ListAsync(actor,offset,pageSize,ct);
            return result is {Outcome:AccountOutcome.Success,Page:{ } page}?Results.Ok(page):result.Outcome switch
            {
                AccountOutcome.Invalid=>Results.BadRequest(),AccountOutcome.Forbidden=>Results.StatusCode(403),
                _=>Results.StatusCode(500)
            };
        }).WithName("listStaffAccountsWithRoles");
        group.MapGet("/staff/{id:guid}",(Guid id,HttpContext ctx,IAccountDirectoryDetails service,CancellationToken ct)
            => Detail(id,ctx,service,AccountGroup.Staff,ct)).WithName("getStaffAccount");
        group.MapGet("/customers/search",async (HttpContext ctx,ICustomerDirectorySearch service,CancellationToken ct,string q="",int offset=0,int pageSize=50)=>
        {
            if(!Guid.TryParse(ctx.User.FindFirstValue(ClaimTypes.NameIdentifier),out var actor))return Results.Unauthorized();
            if(!CustomerDirectorySearchRules.TryNormalize(q,out var term)||offset is <0 or >100000||pageSize is <1 or >100)
                return Results.BadRequest();
            var result=await service.SearchAsync(actor,term,offset,pageSize,ct);
            return result is {Outcome:AccountOutcome.Success,Page:{ } page}?Results.Ok(page):result.Outcome switch
            {
                AccountOutcome.Invalid=>Results.BadRequest(),AccountOutcome.Forbidden=>Results.StatusCode(403),
                _=>Results.StatusCode(500)
            };
        }).WithName("searchCustomerAccounts");
        group.MapGet("/customers/{id:guid}",(Guid id,HttpContext ctx,IAccountDirectoryDetails service,CancellationToken ct)
            => Detail(id,ctx,service,AccountGroup.Customers,ct)).WithName("getCustomerAccount");
        group.MapPatch("/couriers/{id:guid}/restore-pending",async (Guid id,RestorePendingCourierRequest input,HttpContext ctx,
            IPendingCourierRestoration service,CancellationToken ct)=>
        {
            if(!Guid.TryParse(ctx.User.FindFirstValue(ClaimTypes.NameIdentifier),out var actor))return Results.Unauthorized();
            if(!input.Restore)return Results.BadRequest();
            var header=ctx.Request.Headers.IfMatch;
            if(header.Count==0)return Results.StatusCode(428);
            var value=header.ToString();
            if(header.Count!=1||value.Length is <3 or >64||value[0]!='"'||value[^1]!='"'||value[1..^1].Contains('"'))return Results.BadRequest();
            var result=await service.RestorePendingAsync(actor,id,value[1..^1],ctx.TraceIdentifier,ct);
            if(result is {Outcome:AccountOutcome.Success,Account:{ } account})
            {
                ctx.Response.Headers.ETag=string.Concat('"',account.Version,'"');
                return Results.Ok(account);
            }
            return result.Outcome switch
            {
                AccountOutcome.Invalid=>Results.BadRequest(),AccountOutcome.Forbidden=>Results.StatusCode(403),
                AccountOutcome.NotFound=>Results.NotFound(),AccountOutcome.Conflict=>Results.StatusCode(412),
                _=>Results.StatusCode(500)
            };
        }).WithName("restorePendingCourier");
        group.MapPatch("/accounts/{id:guid}/status",async (Guid id,SetAccountStatusRequest input,HttpContext ctx,
            IAccountAdministration service,CancellationToken ct)=>
        {
            if (!Guid.TryParse(ctx.User.FindFirstValue(ClaimTypes.NameIdentifier),out var actor)) return Results.Unauthorized();
            var header=ctx.Request.Headers.IfMatch;
            if (header.Count==0) return Results.StatusCode(428);
            var value=header.ToString();
            if (header.Count!=1 || value.Length is <3 or >64 || value[0]!='"' || value[^1]!='"' || value[1..^1].Contains('"'))
                return Results.BadRequest();
            var result=await service.SetStatusAsync(actor,id,input.Status,value[1..^1],ctx.TraceIdentifier,ct);
            if(result is {Outcome:AccountOutcome.Success,Account:{ } account})
            {
                ctx.Response.Headers.ETag=string.Concat('"',account.Version,'"');
                return Results.Ok(account);
            }
            return result.Outcome switch
            {
                AccountOutcome.Invalid=>Results.BadRequest(),
                AccountOutcome.Forbidden=>Results.StatusCode(403),
                AccountOutcome.NotFound=>Results.NotFound(),
                AccountOutcome.Conflict=>Results.StatusCode(412),
                AccountOutcome.LastAdministrator=>Results.Problem(statusCode:409,extensions:new Dictionary<string,object?>{{"code","last_administrator"}}),
                _=>Results.StatusCode(500)
            };
        }).WithName("setAccountStatus");
    }
    private static async Task<IResult> Detail(Guid id,HttpContext ctx,IAccountDirectoryDetails service,AccountGroup group,CancellationToken ct)
    {
        if(!Guid.TryParse(ctx.User.FindFirstValue(ClaimTypes.NameIdentifier),out var actor))return Results.Unauthorized();
        var result=await service.GetAsync(actor,id,group,ct);
        if(result is {Outcome:AccountOutcome.Success,Detail:{ } detail})
        {
            ctx.Response.Headers.ETag=string.Concat('"',detail.Version,'"');
            return Results.Ok(detail);
        }
        return result.Outcome switch
        {
            AccountOutcome.Invalid=>Results.BadRequest(),AccountOutcome.Forbidden=>Results.StatusCode(403),
            AccountOutcome.NotFound=>Results.NotFound(),_=>Results.StatusCode(500)
        };
    }
    private static async Task<IResult> List(HttpContext ctx,IAccountAdministration service,AccountGroup group,int offset,int pageSize,CancellationToken ct)
    {
        if (!Guid.TryParse(ctx.User.FindFirstValue(ClaimTypes.NameIdentifier),out var actor)) return Results.Unauthorized();
        if (offset is <0 or >100000 || pageSize is <1 or >100) return Results.BadRequest();
        var page=await service.ListAsync(actor,group,offset,pageSize,ct);
        return page is null?Results.StatusCode(403):Results.Ok(page);
    }
}
