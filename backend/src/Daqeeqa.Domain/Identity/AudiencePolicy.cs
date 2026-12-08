namespace Daqeeqa.Domain.Identity;

public static class AudiencePolicy
{
    public static string RoleCode(AuthAudience audience) => audience switch
    {
        AuthAudience.Customer => "customer",
        AuthAudience.Courier => "courier",
        AuthAudience.Admin => "admin",
        _ => throw new ArgumentOutOfRangeException(nameof(audience))
    };

    public static bool Allows(string? status, IEnumerable<string> roles, AuthAudience audience) =>
        status == "Active" && Enum.IsDefined(audience)
        && roles.Contains(RoleCode(audience), StringComparer.Ordinal);
}
