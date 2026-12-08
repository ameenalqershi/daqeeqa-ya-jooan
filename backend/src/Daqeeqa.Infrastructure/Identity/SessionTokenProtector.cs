using System.Security.Cryptography;
using System.Text;

namespace Daqeeqa.Infrastructure.Identity;

public static class SessionTokenProtector
{
    public static string Generate(bool access) => (access ? "a1." : "r1.") + Convert.ToHexString(RandomNumberGenerator.GetBytes(32));

    public static string? Digest(string? token, bool access)
    {
        if (token is not { Length: 67 } || !token.StartsWith(access ? "a1." : "r1.", StringComparison.Ordinal)
            || !token.AsSpan(3).ToString().All(c => c is >= '0' and <= '9' or >= 'A' and <= 'F'))
            return null;
        return Convert.ToHexString(SHA256.HashData(Encoding.ASCII.GetBytes(token)));
    }
}
