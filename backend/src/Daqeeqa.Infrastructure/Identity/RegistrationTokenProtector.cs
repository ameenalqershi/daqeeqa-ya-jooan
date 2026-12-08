using System.Security.Cryptography;
using System.Text;
namespace Daqeeqa.Infrastructure.Identity;
internal static class RegistrationTokenProtector
{
    public static string Generate() => "g1." + Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
    public static string? Digest(string? token) => token is { Length: 67 } && token.StartsWith("g1.",StringComparison.Ordinal)
        && token[3..].All(c => c is >= '0' and <= '9' or >= 'A' and <= 'F')
        ? Convert.ToHexString(SHA256.HashData(Encoding.ASCII.GetBytes(token))) : null;
}
