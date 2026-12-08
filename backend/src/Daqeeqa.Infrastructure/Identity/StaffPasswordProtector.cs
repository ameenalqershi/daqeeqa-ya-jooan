using System.Security.Cryptography;
using System.Text;
namespace Daqeeqa.Infrastructure.Identity;

public static class StaffPasswordProtector
{
    private const int Iterations = 600000;
    public static string Hash(string password)
    {
        if (password is not { Length: >= 12 and <= 128 }) throw new ArgumentException("Invalid password length.");
        var salt = RandomNumberGenerator.GetBytes(16);
        return "p1." + Convert.ToHexString(salt) + "." + Convert.ToHexString(Derive(password,salt));
    }
    private static byte[] Derive(string password, byte[] salt) =>
        Rfc2898DeriveBytes.Pbkdf2(password,salt,Iterations,HashAlgorithmName.SHA256,32);
    public static bool Verify(string? password, string? hash)
    {
        if (password is not { Length: >= 1 and <= 128 }) return false;
        var parts = hash?.Split('.');
        byte[] salt = new byte[16], expected = new byte[32];
        var valid = false;
        if (parts is { Length: 3 } && parts[0] == "p1" && parts[1].Length == 32 && parts[2].Length == 64)
        {
            try { salt = Convert.FromHexString(parts[1]); expected = Convert.FromHexString(parts[2]); valid = true; }
            catch (FormatException) { }
        }
        // Dummy derivation also runs for absent/invalid credentials.
        return CryptographicOperations.FixedTimeEquals(Derive(password,salt),expected) && valid;
    }
    public static string Fingerprint(string hash) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(hash)));
}
