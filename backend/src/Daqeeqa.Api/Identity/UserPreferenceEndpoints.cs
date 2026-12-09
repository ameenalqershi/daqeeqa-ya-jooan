using System.Text.Json.Serialization;
using Daqeeqa.Application.Identity;

namespace Daqeeqa.Api.Identity;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record UpdatePreferencesRequest([property:JsonRequired]string Language,
    [property:JsonRequired]bool NotificationsEnabled,[property:JsonRequired]bool ReduceMotion,bool? LocationEnabled);

public static class UserPreferenceEndpoints
{
    public static void MapUserPreferences(this WebApplication app)
    {
        var group=app.MapGroup("/api/v1/me/preferences").RequireAuthorization("own-profile");
        group.MapGet("",async (HttpContext ctx,IUserPreferences service,CancellationToken ct)=>
        {
            if(ProfileEndpoints.Principal(ctx) is not {} principal)return Results.Unauthorized();
            return Result(ctx,await service.GetAsync(principal,ct));
        }).WithName("getOwnPreferences");
        group.MapPatch("",async (UpdatePreferencesRequest input,HttpContext ctx,IUserPreferences service,CancellationToken ct)=>
        {
            if(ProfileEndpoints.Principal(ctx) is not {} principal)return Results.Unauthorized();
            var header=ctx.Request.Headers.IfMatch;
            if(header.Count==0)return Results.StatusCode(428);
            var v=header.ToString();
            if(header.Count!=1||v.Length is <3 or >64||v[0]!='"'||v[^1]!='"'||v[1..^1].Contains('"'))return Results.BadRequest();
            return Result(ctx,await service.UpdateAsync(principal,input.Language,input.NotificationsEnabled,input.ReduceMotion,input.LocationEnabled,v[1..^1],ct));
        }).WithName("updateOwnPreferences");
    }
    private static IResult Result(HttpContext ctx,PreferencesResult result)
    {
        if(result is {Outcome:ProfileOutcome.Updated,Preferences:{ } preferences})
        {
            ctx.Response.Headers.ETag=string.Concat('"',preferences.Version,'"');return Results.Ok(preferences);
        }
        return result.Outcome switch
        {
            ProfileOutcome.Invalid=>Results.BadRequest(),ProfileOutcome.Conflict=>Results.StatusCode(412),_=>Results.StatusCode(403)
        };
    }
}
