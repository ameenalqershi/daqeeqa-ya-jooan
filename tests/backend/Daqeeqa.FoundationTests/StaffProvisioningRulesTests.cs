using Daqeeqa.Domain.Identity;
namespace Daqeeqa.FoundationTests;

public sealed class StaffProvisioningRulesTests
{
    [Theory]
    [InlineData("administrator",true)]
    [InlineData("supervisor",true)]
    [InlineData("accountant",true)]
    [InlineData("admin",false)]
    [InlineData("customer",false)]
    [InlineData("courier",false)]
    [InlineData("ADMINISTRATOR",false)]
    [InlineData(null,false)]
    public void OnlyDefinedStaffSubrolesAreAssignable(string? role,bool expected)
        => Assert.Equal(expected,StaffProvisioningRules.IsStaffRole(role));

    [Theory]
    [InlineData("motorcycle",true)]
    [InlineData("  سيارة  ",true)]
    [InlineData("",false)]
    [InlineData("   ",false)]
    [InlineData(null,false)]
    [InlineData("invalid\nvalue",false)]
    public void VehicleFieldIsBoundedAndRejectsControlCharacters(string? vehicle,bool expected)
        => Assert.Equal(expected,StaffProvisioningRules.ValidVehicle(vehicle));
}
