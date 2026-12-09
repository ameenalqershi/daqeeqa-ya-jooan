namespace Daqeeqa.Application.Identity;

public sealed record StaffRolePage(IReadOnlyList<AccountDirectoryDetail> Items,int Offset,bool HasMore);
public sealed record StaffRolePageResult(AccountOutcome Outcome,StaffRolePage? Page=null);

public interface IStaffRoleDirectory
{
    Task<StaffRolePageResult> ListAsync(Guid actorId,int offset,int pageSize,CancellationToken ct);
}
