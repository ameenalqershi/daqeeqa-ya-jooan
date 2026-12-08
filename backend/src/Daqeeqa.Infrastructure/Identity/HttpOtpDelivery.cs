using Daqeeqa.Application.Identity;
using Daqeeqa.Domain.Identity;
using Microsoft.Extensions.Configuration;
using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace Daqeeqa.Infrastructure.Identity;

public sealed class OtpDeliveryUnavailableException : Exception
{
    public OtpDeliveryUnavailableException() : base("OTP delivery is unavailable.") { }
}

public sealed class HttpOtpDelivery(HttpClient client, IConfiguration config) : IOtpDelivery
{
    public bool IsConfigured => Uri.TryCreate(config["Authentication:OtpGatewayUrl"],UriKind.Absolute,out var uri)
        && uri.Scheme == Uri.UriSchemeHttps && string.IsNullOrEmpty(uri.UserInfo)
        && string.IsNullOrEmpty(uri.Query) && !string.IsNullOrWhiteSpace(config["Authentication:OtpGatewayToken"]);
    public async Task SendAsync(string phone, AuthAudience audience, string code, CancellationToken cancellationToken)
    {
        if (!IsConfigured) throw new OtpDeliveryUnavailableException();
        using var request = new HttpRequestMessage(HttpMethod.Post,config["Authentication:OtpGatewayUrl"]);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer",config["Authentication:OtpGatewayToken"]);
        request.Content = JsonContent.Create(new { phone, audience = AudiencePolicy.RoleCode(audience), code });
        try
        {
            using var response = await client.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,cancellationToken);
            if (!response.IsSuccessStatusCode) throw new OtpDeliveryUnavailableException();
        }
        catch (HttpRequestException) { throw new OtpDeliveryUnavailableException(); }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested) { throw new OtpDeliveryUnavailableException(); }
    }
}
