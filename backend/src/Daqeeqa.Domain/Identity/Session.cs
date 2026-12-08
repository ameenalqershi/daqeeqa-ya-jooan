namespace Daqeeqa.Domain.Identity;

public sealed class Session
{
    public static readonly TimeSpan AccessLifetime = TimeSpan.FromMinutes(15);
    public static readonly TimeSpan RefreshLifetime = TimeSpan.FromDays(30);
    private Session() { }

    public Session(Guid userId, AuthAudience audience, Guid familyId, string refreshDigest,
        string accessDigest, DateTimeOffset now, DateTimeOffset familyExpiry)
    {
        if (userId == Guid.Empty || familyId == Guid.Empty || !Enum.IsDefined(audience)
            || !ValidDigest(refreshDigest) || !ValidDigest(accessDigest) || refreshDigest == accessDigest
            || familyExpiry <= now || familyExpiry > now.Add(RefreshLifetime))
            throw new ArgumentException("Invalid session.");
        UserId = userId; Audience = audience; FamilyId = familyId; TokenHash = refreshDigest;
        AccessTokenHash = accessDigest; CreatedAt = now; ExpiresAt = familyExpiry;
        AccessExpiresAt = familyExpiry < now.Add(AccessLifetime) ? familyExpiry : now.Add(AccessLifetime);
    }

    public Guid Id { get; private set; } = Guid.NewGuid();
    public uint Version { get; private set; }
    public Guid UserId { get; private set; }
    public string TokenHash { get; private set; } = null!;
    public DateTimeOffset ExpiresAt { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? RevokedAt { get; private set; }
    // Nullable for historical foundation rows; those are never accepted.
    public AuthAudience? Audience { get; private set; }
    public Guid? FamilyId { get; private set; }
    public string? AccessTokenHash { get; private set; }
    public DateTimeOffset? AccessExpiresAt { get; private set; }
    public DateTimeOffset? RotatedAt { get; private set; }

    public bool CanRefresh(AuthAudience audience, DateTimeOffset now) =>
        FamilyId.HasValue && Audience == audience && RevokedAt == null && RotatedAt == null
        && now >= CreatedAt && now < ExpiresAt;

    public bool CanAccess(AuthAudience audience, DateTimeOffset now) =>
        CanRefresh(audience, now) && AccessExpiresAt.HasValue && now < AccessExpiresAt.Value;

    public void Rotate(DateTimeOffset now)
    {
        if (Audience is not { } audience || !CanRefresh(audience, now))
            throw new InvalidOperationException("Session cannot be rotated.");
        RotatedAt = now;
    }

    public void Revoke(DateTimeOffset now) => RevokedAt ??= now;

    private static bool ValidDigest(string? digest) => digest is { Length: 64 } && digest.All(Uri.IsHexDigit);
}
