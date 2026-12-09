using Daqeeqa.Domain.Identity;
namespace Daqeeqa.Application.Identity;

public sealed record OwnProfile(Guid Id,string Name,string Phone,string? Email,string Audience,string Version);
public enum ProfileOutcome { Updated, Invalid, NotFound, Forbidden, Conflict }
public sealed record ProfileUpdateResult(ProfileOutcome Outcome,OwnProfile? Profile = null);

public interface IProfileService
{
    Task<OwnProfile?> GetAsync(SessionPrincipal principal,CancellationToken ct);
    Task<ProfileUpdateResult> UpdateAsync(SessionPrincipal principal,string? name,string? email,string version,string correlationId,CancellationToken ct);
}

public interface IStaffPermissionService
{
    Task<bool> AllowsAsync(Guid actorId,StaffPermission permission,CancellationToken ct);
}
