namespace Daqeeqa.Application.Identity;

public sealed record AccountDirectoryDetail(Guid Id,string Name,string MaskedPhone,string Status,string Version,string[] Roles);
public sealed record AccountDirectoryResult(AccountOutcome Outcome,AccountDirectoryDetail? Detail=null);

public interface IAccountDirectoryDetails
{
    Task<AccountDirectoryResult> GetAsync(Guid actorId,Guid targetId,AccountGroup group,CancellationToken ct);
}
