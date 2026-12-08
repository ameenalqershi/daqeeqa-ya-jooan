using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Daqeeqa.Application.Identity;
using Daqeeqa.Domain.Identity;

namespace Daqeeqa.Infrastructure.Identity;

public sealed class HmacOtpCodeProtector : IOtpCodeProtector
{
    private readonly byte[] _key;

    public HmacOtpCodeProtector(byte[] key)
    {
        ArgumentNullException.ThrowIfNull(key);
        if (key.Length < 32) throw new ArgumentException("OTP key must contain at least 32 bytes.", nameof(key));
        _key = (byte[])key.Clone();
    }

    public string GenerateCode() => RandomNumberGenerator.GetInt32(1_000_000).ToString("D6", CultureInfo.InvariantCulture);

    public string Digest(Guid challengeId, string phone, AuthAudience audience, string code)
    {
        if (challengeId == Guid.Empty || !YemenPhone.IsCanonical(phone) || !Enum.IsDefined(audience)
            || !IsCode(code)) throw new ArgumentException("Invalid OTP input.");
        var data = Encoding.UTF8.GetBytes(FormattableString.Invariant($"otp:v1|{challengeId:N}|{phone}|{(int)audience}|{code}"));
        return Convert.ToHexString(HMACSHA256.HashData(_key, data));
    }

    public bool Matches(OtpChallenge challenge, string code) => IsCode(code)
        && CryptographicOperations.FixedTimeEquals(Convert.FromHexString(challenge.CodeDigest),
            Convert.FromHexString(Digest(challenge.Id, challenge.Phone, challenge.Audience, code)));

    private static bool IsCode(string? code) => code is { Length: 6 } && code.All(char.IsAsciiDigit);
}
