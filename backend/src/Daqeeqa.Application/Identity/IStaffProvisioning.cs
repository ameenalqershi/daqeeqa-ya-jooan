namespace Daqeeqa.Application.Identity;

public sealed record ProvisionedAccount(Guid Id,string Name,string MaskedPhone,string Status,
    string Role,string Version);
public sealed record ProvisioningResult(AccountOutcome Outcome,ProvisionedAccount? Account = null);

public interface IStaffProvisioning
{
    Task<ProvisioningResult> CreateAsync(Guid actor,string? phone,string? name,string? email,string? password,
        string? role,string? vehicle,string correlationId,CancellationToken ct);
    Task<ProvisioningResult> ChangeRoleAsync(Guid actor,Guid target,string? role,string version,string correlationId,CancellationToken ct);
}
