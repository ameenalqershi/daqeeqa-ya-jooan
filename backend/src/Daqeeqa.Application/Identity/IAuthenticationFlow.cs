using Daqeeqa.Domain.Identity;
namespace Daqeeqa.Application.Identity;

public sealed record ChallengeResult(Guid ChallengeId, DateTimeOffset ExpiresAt, int ResendAfterSeconds);
public sealed record VerificationResult(
    [property: System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] SessionTokens? Session,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] string? RegistrationToken);
public sealed record AuthenticationResult<T>(T? Value, string? Error) where T : class
{
    public static AuthenticationResult<T> Success(T value) => new(value, null);
    public static AuthenticationResult<T> Fail(string error) => new(null,error);
}

public interface IAuthenticationFlow
{
    Task<AuthenticationResult<ChallengeResult>> RequestCustomerAsync(string phone, CancellationToken ct);
    Task<AuthenticationResult<ChallengeResult>> RequestStaffAsync(string identifier, string password, AuthAudience audience, CancellationToken ct);
    Task<AuthenticationResult<VerificationResult>> VerifyAsync(Guid challengeId, string code, AuthAudience audience, CancellationToken ct);
    Task<AuthenticationResult<SessionTokens>> RegisterAsync(string registrationToken, string phone, string name, string? email, CancellationToken ct);
}
