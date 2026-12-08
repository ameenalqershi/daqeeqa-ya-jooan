using Daqeeqa.Api.Contracts.V1;
using Daqeeqa.Application.Identity;
using Daqeeqa.Domain.Identity;
using Daqeeqa.Infrastructure.Identity;
using System.Diagnostics;

namespace Daqeeqa.Api.Identity;

public static class AuthenticationEndpoints
{
    public static void MapAuthentication(this WebApplication app)
    {
        var group = app.MapGroup("/api/v1/auth").RequireRateLimiting("authentication");
        group.MapPost("/customer/otp/request", async (CustomerOtpRequest input,HttpContext ctx,CancellationToken ct) =>
            await WithFlow(ctx, f => f.RequestCustomerAsync(input.Phone,ct))).WithName("requestCustomerOtp");
        group.MapPost("/customer/otp/verify", async (CustomerOtpVerifyRequest input,HttpContext ctx,CancellationToken ct) =>
            await WithFlow(ctx, f => f.VerifyAsync(input.ChallengeId,input.Code,AuthAudience.Customer,ct))).WithName("verifyCustomerOtp");
        group.MapPost("/customer/register", async (CustomerRegistrationRequest input,HttpContext ctx,CancellationToken ct) =>
            await WithFlow(ctx, f => f.RegisterAsync(input.RegistrationToken,input.Phone,input.Name,input.Email,ct))).WithName("registerCustomer");
        group.MapPost("/staff/login", async (StaffLoginRequest input,HttpContext ctx,CancellationToken ct) =>
            TryAudience(input.Audience,out var audience) && audience != AuthAudience.Customer
                ? await WithFlow(ctx, f => f.RequestStaffAsync(input.Identifier,input.Password,audience,ct))
                : Failure(ctx,"invalid_credentials")).WithName("loginStaff");
        group.MapPost("/staff/mfa/verify", async (StaffMfaVerifyRequest input,HttpContext ctx,CancellationToken ct) =>
            TryAudience(input.Audience,out var audience) && audience != AuthAudience.Customer
                ? await WithFlow(ctx, f => f.VerifyAsync(input.ChallengeId,input.Code,audience,ct))
                : Failure(ctx,"invalid_otp")).WithName("verifyStaffMfa");
        group.MapPost("/refresh", async (RefreshRequest input,ISessionService sessions,HttpContext ctx,CancellationToken ct) =>
        {
            if (!TryAudience(input.Audience,out var audience)) return Failure(ctx,"invalid_session");
            var tokens = await sessions.RefreshAsync(input.RefreshToken,audience,ct);
            return tokens is null ? Failure(ctx,"invalid_session") : Results.Ok(tokens);
        }).WithName("refreshSession");
        group.MapPost("/logout", async (RefreshRequest input,ISessionService sessions,HttpContext ctx,CancellationToken ct) =>
        {
            if (!TryAudience(input.Audience,out var audience)) return Failure(ctx,"invalid_session");
            await sessions.RevokeAsync(input.RefreshToken,audience,ct);
            return Results.Ok(new LogoutResponse(true));
        }).WithName("logoutSession");
    }

    private static async Task<IResult> WithFlow<T>(HttpContext ctx,Func<IAuthenticationFlow,Task<AuthenticationResult<T>>> action) where T:class
    {
        if (AuthConfiguration.GetOtpKey(ctx.RequestServices.GetRequiredService<IConfiguration>()) is null)
            return Failure(ctx,"otp_unavailable");
        var result = await action(ctx.RequestServices.GetRequiredService<IAuthenticationFlow>());
        return result.Value is { } value ? Results.Ok(value) : Failure(ctx,result.Error ?? "access_denied");
    }

    private static bool TryAudience(string? value,out AuthAudience audience)
    {
        audience = value switch { "customer" => AuthAudience.Customer, "courier" => AuthAudience.Courier,
            "admin" => AuthAudience.Admin, _ => (AuthAudience)0 };
        return Enum.IsDefined(audience);
    }

    private static IResult Failure(HttpContext ctx,string code)
    {
        var status = code switch
        {
            "invalid_phone" or "invalid_registration" => 400,
            "rate_limited" => 429,
            "otp_unavailable" => 503,
            "access_denied" => 403,
            _ => 401
        };
        return Results.Problem(statusCode:status,extensions:new Dictionary<string,object?>
        {
            ["code"]=code, ["traceId"]=Activity.Current?.Id ?? ctx.TraceIdentifier,
            ["errors"]=new Dictionary<string,string[]>()
        });
    }
}
