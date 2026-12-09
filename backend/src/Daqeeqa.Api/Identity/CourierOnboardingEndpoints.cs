using System.Security.Claims;
using System.Text.Json.Serialization;
using Daqeeqa.Application.Identity;
using Daqeeqa.Infrastructure.Identity;

namespace Daqeeqa.Api.Identity;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ReviewCourierRequest(string Decision,string? IdentityNumber);
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ReopenCourierReviewRequest([property:JsonRequired]bool Reopen);
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record CourierEnrollmentRequest(string Phone);
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record CompleteCourierEnrollmentRequest(Guid ChallengeId,string Code,string Password);

public static class CourierOnboardingEndpoints
{
    public static void MapCourierOnboarding(this WebApplication app)
    {
        var admin=app.MapGroup("/api/v1/admin/couriers").RequireAuthorization("admin");
        admin.MapGet("/{id:guid}/review",async (Guid id,HttpContext ctx,ICourierReview service,CancellationToken ct)=>
        {
            if(!Guid.TryParse(ctx.User.FindFirstValue(ClaimTypes.NameIdentifier),out var actor))return Results.Unauthorized();
            return ReviewResult(ctx,await service.GetAsync(actor,id,ct));
        }).WithName("getCourierReview");
        admin.MapPatch("/{id:guid}/review",async (Guid id,ReviewCourierRequest input,HttpContext ctx,ICourierReview service,CancellationToken ct)=>
        {
            if(!Guid.TryParse(ctx.User.FindFirstValue(ClaimTypes.NameIdentifier),out var actor))return Results.Unauthorized();
            var header=ctx.Request.Headers.IfMatch;
            if(header.Count==0)return Results.StatusCode(428);
            var v=header.ToString();
            if(header.Count!=1||v.Length is <3 or >64||v[0]!='"'||v[^1]!='"'||v[1..^1].Contains('"'))return Results.BadRequest();
            return ReviewResult(ctx,await service.ReviewAsync(actor,id,input.Decision,input.IdentityNumber,v[1..^1],ctx.TraceIdentifier,ct));
        }).WithName("reviewCourierIdentity");
        admin.MapPatch("/{id:guid}/review/reopen",async (Guid id,ReopenCourierReviewRequest input,HttpContext ctx,ICourierReview service,CancellationToken ct)=>
        {
            if(!Guid.TryParse(ctx.User.FindFirstValue(ClaimTypes.NameIdentifier),out var actor))return Results.Unauthorized();
            if(!input.Reopen)return Results.BadRequest();
            var header=ctx.Request.Headers.IfMatch;
            if(header.Count==0)return Results.StatusCode(428);
            var v=header.ToString();
            if(header.Count!=1||v.Length is <3 or >64||v[0]!='"'||v[^1]!='"'||v[1..^1].Contains('"'))return Results.BadRequest();
            return ReviewResult(ctx,await service.ReopenAsync(actor,id,v[1..^1],ctx.TraceIdentifier,ct));
        }).WithName("reopenCourierReview");
        var enroll=app.MapGroup("/api/v1/auth/courier/enrollment").RequireRateLimiting("authentication");
        enroll.MapPost("/request",async (CourierEnrollmentRequest input,HttpContext ctx,CancellationToken ct)=>
        {
            if(AuthConfiguration.GetOtpKey(ctx.RequestServices.GetRequiredService<IConfiguration>()) is null)return Results.StatusCode(503);
            return AuthResult(await ctx.RequestServices.GetRequiredService<ICourierEnrollment>().RequestAsync(input.Phone,ct));
        }).WithName("requestCourierEnrollment");
        enroll.MapPost("/complete",async (CompleteCourierEnrollmentRequest input,HttpContext ctx,CancellationToken ct)=>
        {
            if(AuthConfiguration.GetOtpKey(ctx.RequestServices.GetRequiredService<IConfiguration>()) is null)return Results.StatusCode(503);
            return AuthResult(await ctx.RequestServices.GetRequiredService<ICourierEnrollment>().CompleteAsync(input.ChallengeId,input.Code,input.Password,ct));
        }).WithName("completeCourierEnrollment");
    }
    private static IResult ReviewResult(HttpContext ctx,CourierReviewResult result)
    {
        if(result is {Outcome:AccountOutcome.Success,Review:{ } review})
        {
            ctx.Response.Headers.ETag=string.Concat('"',review.Version,'"');return Results.Ok(review);
        }
        return result.Outcome switch
        {
            AccountOutcome.Forbidden=>Results.StatusCode(403),AccountOutcome.NotFound=>Results.NotFound(),
            AccountOutcome.Conflict=>Results.StatusCode(412),AccountOutcome.Unavailable=>Results.StatusCode(503),
            _=>Results.BadRequest()
        };
    }
    private static IResult AuthResult<T>(AuthenticationResult<T> result) where T:class =>
        result.Value is { } value?Results.Ok(value):Results.Problem(statusCode:result.Error switch
        {
            "invalid_phone" or "invalid_registration"=>400,"otp_unavailable"=>503,_=>401
        },extensions:new Dictionary<string,object?>{{"code",result.Error}});
}
