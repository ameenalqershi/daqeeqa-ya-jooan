namespace Daqeeqa.Domain.Identity;

public static class StaffProvisioningRules
{
    public static bool IsStaffRole(string? role) => role is "administrator" or "supervisor" or "accountant" or "support";
    public static bool IsProvisionableRole(string? role) => IsStaffRole(role) || role == "courier";
    public static bool IsValidVehicle(string? value) => !string.IsNullOrWhiteSpace(value) && value.Length<=64 && !value.Any(char.IsControl);
    public static bool IsValidIdentityNumber(string? value) => value is {Length:>=4 and <=32} && value.All(char.IsAsciiLetterOrDigit);
    public static bool IsValidPassword(string? password) => password is {Length:>=12 and <=128} && !password.Any(char.IsControl);
}
