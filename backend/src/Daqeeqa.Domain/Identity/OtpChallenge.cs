namespace Daqeeqa.Domain.Identity;

public enum AuthAudience { Customer = 1, Courier = 2, Admin = 3 }
public enum OtpOutcome { Verified, Invalid, Expired, Exhausted, Consumed }

/// <summary>A single-use verification challenge, bound to a phone and application audience.</summary>
public sealed class OtpChallenge
{
    public const int MaximumAttempts = 5;
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(5);
    public static readonly TimeSpan ResendCooldown = TimeSpan.FromSeconds(60);
    private OtpChallenge() { }

    public OtpChallenge(Guid id, string phone, AuthAudience audience, string digest, DateTimeOffset now)
    {
        if (id == Guid.Empty || !YemenPhone.IsCanonical(phone) || !Enum.IsDefined(audience)
            || digest is null || digest.Length != 64 || !digest.All(Uri.IsHexDigit))
            throw new ArgumentException("Invalid challenge.");
        Id = id; Phone = phone; Audience = audience; CodeDigest = digest;
        CreatedAt = now; ExpiresAt = now.Add(Lifetime);
    }

    public Guid Id { get; private set; }
    public uint Version { get; private set; }
    public string Phone { get; private set; } = null!;
    public AuthAudience Audience { get; private set; }
    public string CodeDigest { get; private set; } = null!;
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset ExpiresAt { get; private set; }
    public int FailedAttempts { get; private set; }
    public DateTimeOffset? ConsumedAt { get; private set; }
    public bool CanResend(DateTimeOffset now) => now >= CreatedAt.Add(ResendCooldown);

    public void Invalidate(DateTimeOffset now) => ConsumedAt ??= now;

    public OtpOutcome Verify(bool digestMatches, DateTimeOffset now)
    {
        if (ConsumedAt.HasValue) return OtpOutcome.Consumed;
        if (now >= ExpiresAt || now < CreatedAt) return OtpOutcome.Expired;
        if (FailedAttempts >= MaximumAttempts) return OtpOutcome.Exhausted;
        if (!digestMatches)
        {
            FailedAttempts++;
            return FailedAttempts >= MaximumAttempts ? OtpOutcome.Exhausted : OtpOutcome.Invalid;
        }
        ConsumedAt = now;
        return OtpOutcome.Verified;
    }
}
