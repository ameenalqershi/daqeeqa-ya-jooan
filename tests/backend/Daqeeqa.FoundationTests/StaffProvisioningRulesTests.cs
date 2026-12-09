using Daqeeqa.Domain.Identity;
using Daqeeqa.Infrastructure.Identity;
using Microsoft.Extensions.Configuration;

namespace Daqeeqa.FoundationTests;

public sealed class StaffProvisioningRulesTests
{
    [Theory]
    [InlineData("administrator",true)]
    [InlineData("supervisor",true)]
    [InlineData("accountant",true)]
    [InlineData("support",true)]
    [InlineData("admin",false)]
    [InlineData("courier",false)]
    [InlineData("customer",false)]
    [InlineData("ADMINISTRATOR",false)]
    [InlineData(null,false)]
    public void OnlyExplicitStaffSubrolesAreAssignable(string? role,bool allowed)
        =>Assert.Equal(allowed,StaffProvisioningRules.IsStaffRole(role));

    [Fact]
    public void SupportRoleDoesNotImplicitlyGainOtherPrivileges()
    {
        foreach(var permission in Enum.GetValues<StaffPermission>())
            Assert.False(StaffAccessPolicy.Allows("Active",["admin","support"],permission));
    }

    [Fact]
    public void IdentityEncryptionFailsClosedAndUsesRandomNonce()
    {
        var empty=new ConfigurationBuilder().Build();
        Assert.Null(CourierIdentityProtector.Protect(empty,"SYNTHETIC123",Guid.NewGuid()));
        var config=new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?>
        {
            ["Identity:DocumentEncryptionKey"]=Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32))
        }).Build();
        var owner=Guid.NewGuid();
        var a=Assert.IsType<string>(CourierIdentityProtector.Protect(config,"SYNTHETIC123",owner));
        var b=Assert.IsType<string>(CourierIdentityProtector.Protect(config,"SYNTHETIC123",owner));
        Assert.StartsWith("v1.",a);
        Assert.NotEqual(a,b);
        Assert.DoesNotContain("SYNTHETIC123",a);
        Assert.True(CourierIdentityProtector.Matches(config,a,"SYNTHETIC123",owner));
        Assert.False(CourierIdentityProtector.Matches(config,a,"SYNTHETIC124",owner));
        Assert.Null(CourierIdentityProtector.Matches(config,a,"SYNTHETIC123",Guid.NewGuid()));
        Assert.Null(CourierIdentityProtector.Matches(empty,a,"SYNTHETIC123",owner));
        Assert.Null(CourierIdentityProtector.Matches(config,"v1.invalid!","SYNTHETIC123",owner));
    }
    [Theory]
    [InlineData("motorcycle",true)]
    [InlineData("  سيارة  ",true)]
    [InlineData("",false)]
    [InlineData("   ",false)]
    [InlineData(null,false)]
    [InlineData("invalid\nvalue",false)]
    public void VehicleFieldRejectsInvalidValues(string? vehicle,bool expected)
        =>Assert.Equal(expected,StaffProvisioningRules.IsValidVehicle(vehicle));
}
