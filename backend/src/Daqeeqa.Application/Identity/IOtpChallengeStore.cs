using Daqeeqa.Domain.Identity;

namespace Daqeeqa.Application.Identity;

public enum OtpIssueStatus { Issued, RateLimited }

/// <summary>Atomic persistence operations: issue invalidates prior same-audience challenges; verification consumes once.</summary>
public interface IOtpChallengeStore
{
    Task<OtpIssueStatus> IssueAsync(OtpChallenge challenge, CancellationToken cancellationToken);
    Task<OtpOutcome> VerifyAsync(Guid id, string phone, AuthAudience audience, string code,
        DateTimeOffset now, CancellationToken cancellationToken);
}
