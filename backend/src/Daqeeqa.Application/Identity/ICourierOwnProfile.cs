namespace Daqeeqa.Application.Identity;

public sealed record CourierDocumentStatus(string Kind,string MaskedNumber,string Status);
public sealed record CourierOwnProfile(string VehicleType,CourierDocumentStatus[] Documents);
public interface ICourierOwnProfile
{
    Task<CourierOwnProfile?> GetAsync(SessionPrincipal principal,CancellationToken ct);
}
