namespace Daqeeqa.Domain.Identity;

public enum StaffPermission
{
    ReadCustomers, ReadCouriers, ManageCouriers, ManageStaff, SuspendAccounts, ReadFinance, ApproveSettlement, ReviewCourierIdentity, ManageCatalog
}

/// <summary>Audience membership alone grants no administrative capability. Subroles are additive and deny by default.</summary>
public static class StaffAccessPolicy
{
    public const string Administrator = "administrator";
    public const string Supervisor = "supervisor";
    public const string Accountant = "accountant";
    public const string Support = "support";

    public static bool Allows(string? status, IEnumerable<string> roles, StaffPermission permission)
    {
        if (status != "Active" || !Enum.IsDefined(permission)) return false;
        var granted = roles.ToHashSet(StringComparer.Ordinal);
        if (!granted.Contains("admin")) return false;
        if (granted.Contains(Administrator)) return true;
        return permission switch
        {
            StaffPermission.ReadCustomers or StaffPermission.ReadCouriers or StaffPermission.ManageCouriers
                => granted.Contains(Supervisor),
            StaffPermission.ReadFinance => granted.Contains(Accountant),
            // Support permissions will be assigned in the support module; no directory access by default.
            _ => false
        };
    }

    public static bool CanRemoveAdministrator(bool targetIsActiveAdministrator, int activeAdministratorCount)
        => !targetIsActiveAdministrator || activeAdministratorCount > 1;
}
