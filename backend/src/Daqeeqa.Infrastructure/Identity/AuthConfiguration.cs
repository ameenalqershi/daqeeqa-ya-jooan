using Microsoft.Extensions.Configuration;
namespace Daqeeqa.Infrastructure.Identity;

public static class AuthConfiguration
{
    public static byte[]? GetOtpKey(IConfiguration configuration)
    {
        var value = configuration["Authentication:OtpHmacKey"];
        if (string.IsNullOrWhiteSpace(value)) return null;
        try { var key = Convert.FromBase64String(value); return key.Length >= 32 ? key : null; }
        catch (FormatException) { return null; }
    }
}
