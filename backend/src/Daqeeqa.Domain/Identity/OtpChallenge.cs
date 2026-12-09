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

    public OtpChallenge(Guid id, string phone, AuthAudience audience, string digest, DateTimeOffset now, Guid? staffUserId = null, string? staffCredentialDigest = null, bool isCourierEnrollment = false)
    {
        if (id == Guid.Empty || !YemenPhone.IsCanonical(phone) || !Enum.IsDefined(audience)
            || digest is null || digest.Length != 64 || !digest.All(Uri.IsHexDigit))
            throw new ArgumentException("Invalid challenge.");
        Id = id; Phone = phone; Audience = audience; CodeDigest = digest;
        if (isCourierEnrollment)
        {
            if (audience != AuthAudience.Courier || staffUserId is null || staffUserId == Guid.Empty || staffCredentialDigest is not null)
                throw new ArgumentException("Invalid courier enrollment binding.");
        }
        else if ((staffUserId.HasValue || staffCredentialDigest is not null)
            && (audience == AuthAudience.Customer || staffUserId is null || staffUserId == Guid.Empty
                || staffCredentialDigest is not { Length: 64 } || !staffCredentialDigest.All(Uri.IsHexDigit)))
            throw new ArgumentException("Invalid staff binding.");
        StaffUserId = staffUserId; StaffCredentialDigest = staffCredentialDigest; IsCourierEnrollment = isCourierEnrollment;
        CreatedAt = now; ExpiresAt = now.Add(Lifetime);
    }

    public Guid Id { get; private set; }
    public uint Version { get; private set; }
    public string Phone { get; private set; } = null!;
    public AuthAudience Audience { get; private set; }
    public string CodeDigest { get; private set; } = null!;
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset ExpiresAt { get; private set; }
    public bool IsCourierEnrollment { get; private set; }
    public Guid? StaffUserId { get; private set; }
    public string? StaffCredentialDigest { get; private set; }
    public string? RegistrationDigest { get; private set; }
    public DateTimeOffset? RegistrationExpiresAt { get; private set; }
    public DateTimeOffset? RegistrationUsedAt { get; private set; }

    public void GrantRegistration(string digest, DateTimeOffset now)
    {
        if (Audience != AuthAudience.Customer || !IsVerified || ConsumedAt != now || RegistrationDigest is not null
            || digest is not { Length: 64 } || !digest.All(Uri.IsHexDigit))
            throw new InvalidOperationException("Registration grant not permitted.");
        RegistrationDigest = digest; RegistrationExpiresAt = now.AddMinutes(10);
    }

    public bool TryConsumeRegistration(DateTimeOffset now)
    {
        if (Audience != AuthAudience.Customer || RegistrationDigest is null || !RegistrationExpiresAt.HasValue
            || RegistrationUsedAt.HasValue || !ConsumedAt.HasValue || now < ConsumedAt || now >= RegistrationExpiresAt)
            return false;
        RegistrationUsedAt = now;
        return true;
    }

    public int FailedAttempts { get; private set; }
    public bool IsVerified { get; private set; }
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
        IsVerified = true;
        return OtpOutcome.Verified;
    }
}
