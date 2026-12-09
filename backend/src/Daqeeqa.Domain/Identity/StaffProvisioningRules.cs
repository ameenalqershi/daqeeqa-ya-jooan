namespace Daqeeqa.Domain.Identity;

public static class StaffProvisioningRules
{
    public static bool IsStaffRole(string? role) => role is StaffAccessPolicy.Administrator
        or StaffAccessPolicy.Supervisor or StaffAccessPolicy.Accountant;
    public static bool ValidVehicle(string? vehicle) => vehicle is not null
        && vehicle.Trim().Length is > 0 and <= 64 && !vehicle.Any(char.IsControl);
}
