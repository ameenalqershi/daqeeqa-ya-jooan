using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text.Encodings.Web;
using Daqeeqa.Application.Identity;
using Daqeeqa.Domain.Identity;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace Daqeeqa.Api.Identity;

public sealed class AudienceAuthenticationHandler(IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger, UrlEncoder encoder, ISessionService sessions)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options,logger,encoder)
{
    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var header = Request.Headers.Authorization;
        if (header.Count == 0) return AuthenticateResult.NoResult();
        if (header.Count != 1 || !AuthenticationHeaderValue.TryParse(header[0],out var parsed)
            || !string.Equals(parsed.Scheme,"Bearer",StringComparison.OrdinalIgnoreCase) || parsed.Parameter is null)
            return AuthenticateResult.Fail("Invalid access token.");
        var audience = Scheme.Name switch
        {
            "customer" => AuthAudience.Customer, "courier" => AuthAudience.Courier, "admin" => AuthAudience.Admin,
            _ => throw new InvalidOperationException("Unregistered authentication audience.")
        };
        var principal = await sessions.AuthenticateAsync(parsed.Parameter,audience,Context.RequestAborted);
        if (principal is null) return AuthenticateResult.Fail("Invalid access token.");
        var identity = new ClaimsIdentity([
            new Claim(ClaimTypes.NameIdentifier,principal.UserId.ToString("D")),
            new Claim(ClaimTypes.Role,AudiencePolicy.RoleCode(audience))
        ],Scheme.Name);
        return AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity),Scheme.Name));
    }
}
