namespace Daqeeqa.Application.Identity;
public interface IStaffLoginThrottle
{
    Task<bool> TryAcquireAsync(string subject, CancellationToken ct);
}
