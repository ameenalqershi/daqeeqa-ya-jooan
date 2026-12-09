using Daqeeqa.Domain.Identity;
namespace Daqeeqa.Application.Identity;

public enum AccountGroup { Staff, Customers, Couriers }
public enum AccountOutcome { Success, Invalid, Forbidden, NotFound, Conflict, LastAdministrator, Unavailable }
public sealed record AccountSummary(Guid Id,string Name,string MaskedPhone,string Status,string Version);
public sealed record AccountPage(IReadOnlyList<AccountSummary> Items,int Offset,bool HasMore);
public sealed record AccountResult(AccountOutcome Outcome,AccountSummary? Account = null);

public interface IAccountAdministration
{
    Task<AccountPage?> ListAsync(Guid actorId,AccountGroup group,int offset,int pageSize,CancellationToken ct);
    Task<AccountResult> SetStatusAsync(Guid actorId,Guid targetId,string status,string version,string correlationId,CancellationToken ct);
}

public interface IPendingCourierRestoration
{
    Task<AccountResult> RestorePendingAsync(Guid actorId,Guid targetId,string version,string correlationId,CancellationToken ct);
}
