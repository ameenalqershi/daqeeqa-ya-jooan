using Daqeeqa.Application.Time;
using Daqeeqa.Domain.Identity;

namespace Daqeeqa.Application.Identity;

/// <summary>Delivery must be supplied by a trusted server-side adapter; code is never part of the result.</summary>
public interface IOtpDelivery
{
    Task SendAsync(string phone, AuthAudience audience, string code, CancellationToken cancellationToken);
}

public sealed record OtpIssueResult(OtpIssueStatus Status, Guid? ChallengeId, DateTimeOffset? ExpiresAt);

public sealed class OtpIssuanceService(IOtpChallengeStore store, IOtpCodeProtector protector,
    IOtpDelivery delivery, IClock clock)
{
    public async Task<OtpIssueResult> RequestAsync(string phone, AuthAudience audience, CancellationToken cancellationToken)
    {
        if (!YemenPhone.TryNormalize(phone, out var canonical) || !Enum.IsDefined(audience))
            throw new ArgumentException("Invalid authentication request.");
        var id = Guid.NewGuid();
        var code = protector.GenerateCode();
        var challenge = new OtpChallenge(id, canonical, audience, protector.Digest(id, canonical, audience, code), clock.UtcNow);
        var status = await store.IssueAsync(challenge, cancellationToken);
        if (status != OtpIssueStatus.Issued) return new(status, null, null);
        // Persist first, so a delivered code can never bypass durable throttling or consumption.
        await delivery.SendAsync(canonical, audience, code, cancellationToken);
        return new(status, id, challenge.ExpiresAt);
    }
}
