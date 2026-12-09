using System.Security.Claims;
using System.Text.Json.Serialization;
using Daqeeqa.Application.Identity;
using Daqeeqa.Domain.Identity;

namespace Daqeeqa.Api.Identity;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record CreateStaffRequest(string Name,string Phone,string? Email,string Password,string Role);
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record CreateCourierRequest(string Name,string Phone,string VehicleType,string IdentityNumber);
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ChangeStaffRoleRequest(string Role);

public static class StaffProvisioningEndpoints
{
    public static void MapStaffProvisioning(this WebApplication app)
    {
        var group=app.MapGroup("/api/v1/admin").RequireAuthorization("admin");
        group.MapPost("/staff",async (CreateStaffRequest input,HttpContext ctx,IStaffProvisioning service,CancellationToken ct)=>
        {
            if(!Guid.TryParse(ctx.User.FindFirstValue(ClaimTypes.NameIdentifier),out var actor))return Results.Unauthorized();
            if(!StaffProvisioningRules.IsStaffRole(input.Role))return Results.BadRequest();
            return Result(ctx,await service.CreateAsync(actor,new(input.Name,input.Phone,input.Email,input.Password,input.Role,null),ctx.TraceIdentifier,ct),true);
        }).WithName("createStaffAccount");
        group.MapPost("/couriers",async (CreateCourierRequest input,HttpContext ctx,IStaffProvisioning service,CancellationToken ct)=>
        {
            if(!Guid.TryParse(ctx.User.FindFirstValue(ClaimTypes.NameIdentifier),out var actor))return Results.Unauthorized();
            return Result(ctx,await service.CreateAsync(actor,new(input.Name,input.Phone,null,null,"courier",input.VehicleType,input.IdentityNumber),ctx.TraceIdentifier,ct),true);
        }).WithName("createCourierAccount");
        group.MapPatch("/staff/{id:guid}/role",async (Guid id,ChangeStaffRoleRequest input,HttpContext ctx,IStaffProvisioning service,CancellationToken ct)=>
        {
            if(!Guid.TryParse(ctx.User.FindFirstValue(ClaimTypes.NameIdentifier),out var actor))return Results.Unauthorized();
            var header=ctx.Request.Headers.IfMatch;
            if(header.Count==0)return Results.StatusCode(428);
            var v=header.ToString();
            if(header.Count!=1||v.Length is <3 or >64||v[0]!='"'||v[^1]!='"'||v[1..^1].Contains('"'))return Results.BadRequest();
            return Result(ctx,await service.ChangeRoleAsync(actor,id,input.Role,v[1..^1],ctx.TraceIdentifier,ct),false);
        }).WithName("changeStaffRole");
    }
    private static IResult Result(HttpContext ctx,AccountResult result,bool create)
    {
        if(result is {Outcome:AccountOutcome.Success,Account:{ } account})
        {
            ctx.Response.Headers.ETag=string.Concat('"',account.Version,'"');
            return Results.Ok(account);
        }
        return result.Outcome switch
        {
            AccountOutcome.Invalid=>Results.BadRequest(),
            AccountOutcome.Unavailable=>Results.StatusCode(503),
            AccountOutcome.Forbidden=>Results.StatusCode(403),
            AccountOutcome.NotFound=>Results.NotFound(),
            AccountOutcome.Conflict=>Results.StatusCode(create?409:412),
            AccountOutcome.LastAdministrator=>Results.Problem(statusCode:409,extensions:new Dictionary<string,object?>{{"code","last_administrator"}}),
            _=>Results.StatusCode(500)
        };
    }
}
