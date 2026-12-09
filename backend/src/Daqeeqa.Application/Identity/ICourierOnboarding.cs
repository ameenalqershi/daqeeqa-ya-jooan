namespace Daqeeqa.Application.Identity;

public sealed record CourierReview(Guid UserId,string Name,string VehicleType,string MaskedIdentityNumber,string ReviewStatus,string AccountStatus,string Version);
public sealed record CourierReviewResult(AccountOutcome Outcome,CourierReview? Review=null);
public sealed record CourierEnrollmentResult(bool Enrolled);
public interface ICourierReview
{
    Task<CourierReviewResult> GetAsync(Guid actorId,Guid userId,CancellationToken ct);
    Task<CourierReviewResult> ReopenAsync(Guid actorId,Guid userId,string version,string correlationId,CancellationToken ct);
    Task<CourierReviewResult> ReviewAsync(Guid actorId,Guid userId,string decision,string? identityNumber,string version,string correlationId,CancellationToken ct);
}
public interface ICourierEnrollment
{
    Task<AuthenticationResult<ChallengeResult>> RequestAsync(string phone,CancellationToken ct);
    Task<AuthenticationResult<CourierEnrollmentResult>> CompleteAsync(Guid challengeId,string code,string password,CancellationToken ct);
}
