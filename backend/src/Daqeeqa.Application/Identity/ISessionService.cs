using Daqeeqa.Domain.Identity;
namespace Daqeeqa.Application.Identity;

public sealed record SessionTokens(string AccessToken, string RefreshToken, DateTimeOffset AccessExpiresAt,
    DateTimeOffset RefreshExpiresAt);
public sealed record SessionPrincipal(Guid UserId, AuthAudience Audience);

/// <summary>Issue is an internal operation for a verified authentication flow, never a public endpoint.</summary>
public interface ISessionService
{
    Task<SessionTokens?> IssueForVerifiedUserAsync(Guid userId, AuthAudience audience, CancellationToken ct);
    Task<SessionTokens?> RefreshAsync(string refreshToken, AuthAudience audience, CancellationToken ct);
    Task<SessionPrincipal?> AuthenticateAsync(string accessToken, AuthAudience audience, CancellationToken ct);
    Task RevokeAsync(string refreshToken, AuthAudience audience, CancellationToken ct);
}
