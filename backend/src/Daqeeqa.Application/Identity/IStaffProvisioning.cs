namespace Daqeeqa.Application.Identity;

public sealed record ProvisionAccount(string Name,string Phone,string? Email,string? Password,string Role,string? VehicleType,string? IdentityNumber = null);
public interface IStaffProvisioning
{
    Task<AccountResult> CreateAsync(Guid actorId,ProvisionAccount input,string correlationId,CancellationToken ct);
    Task<AccountResult> ChangeRoleAsync(Guid actorId,Guid targetId,string role,string version,string correlationId,CancellationToken ct);
}
