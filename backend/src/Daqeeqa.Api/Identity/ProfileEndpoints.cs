using System.Security.Claims;
using System.Text.Json.Serialization;
using Daqeeqa.Application.Identity;
using Daqeeqa.Domain.Identity;

namespace Daqeeqa.Api.Identity;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record UpdateOwnProfileRequest(
    [property: JsonRequired] string Name,
    [property: JsonRequired] string? Email);

public static class ProfileEndpoints
{
    public static void MapProfiles(this WebApplication app)
    {
        var group = app.MapGroup("/api/v1/me").RequireAuthorization("own-profile");
        group.MapGet("/courier",async (HttpContext ctx,ICourierOwnProfile service,CancellationToken ct)=>
        {
            if(Principal(ctx) is not {} principal)return Results.Unauthorized();
            if(principal.Audience!=AuthAudience.Courier)return Results.StatusCode(403);
            var profile=await service.GetAsync(principal,ct);
            return profile is null?Results.NotFound():Results.Ok(profile);
        }).WithName("getOwnCourierProfile");
        group.MapGet("", async (HttpContext ctx,IProfileService profiles,CancellationToken ct) =>
        {
            if (Principal(ctx) is not { } principal) return Results.Unauthorized();
            var profile = await profiles.GetAsync(principal,ct);
            if (profile is null) return Results.Forbid(authenticationSchemes:[AudiencePolicy.RoleCode(principal.Audience)]);
            ctx.Response.Headers.ETag = Quote(profile.Version);
            return Results.Ok(profile);
        }).WithName("getOwnProfile");

        group.MapPatch("", async (UpdateOwnProfileRequest input,HttpContext ctx,IProfileService profiles,CancellationToken ct) =>
        {
            if (Principal(ctx) is not { } principal) return Results.Unauthorized();
            if (principal.Audience != AuthAudience.Customer) return Results.StatusCode(403);
            var header = ctx.Request.Headers.IfMatch;
            if (header.Count == 0) return Results.StatusCode(428);
            var value = header.ToString();
            if (header.Count != 1 || value.Length < 3 || value.Length > 64 || value[0] != '"' || value[^1] != '"'
                || value[1..^1].Contains('"')) return Results.BadRequest();
            var result = await profiles.UpdateAsync(principal,input.Name,input.Email,value[1..^1],ctx.TraceIdentifier,ct);
            if (result is { Outcome:ProfileOutcome.Updated,Profile:{ } updated })
            {
                ctx.Response.Headers.ETag = Quote(updated.Version);
                return Results.Ok(updated);
            }
            return result.Outcome switch
            {
                ProfileOutcome.Invalid => Results.BadRequest(),
                ProfileOutcome.Conflict => Results.StatusCode(412),
                _ => Results.StatusCode(403)
            };
        }).WithName("updateOwnProfile");
    }

    private static string Quote(string value) => "\"" + value + "\"";

    internal static SessionPrincipal? Principal(HttpContext ctx)
    {
        var identities = ctx.User.Identities.Where(i => i.IsAuthenticated).ToArray();
        if (identities.Length != 1) return null;
        var identity = identities[0];
        var audience = identity.AuthenticationType switch
        {
            "customer" => AuthAudience.Customer, "courier" => AuthAudience.Courier,
            "admin" => AuthAudience.Admin, _ => (AuthAudience)0
        };
        return Enum.IsDefined(audience) && Guid.TryParse(identity.FindFirst(ClaimTypes.NameIdentifier)?.Value,out var id)
            ? new(id,audience) : null;
    }
}
