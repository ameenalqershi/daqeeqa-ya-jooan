using Daqeeqa.Domain.Identity;
namespace Daqeeqa.FoundationTests;

public sealed class StaffAccessPolicyTests
{
    [Theory]
    [InlineData("Active","administrator",StaffPermission.ManageStaff,true)]
    [InlineData("Active","supervisor",StaffPermission.ManageStaff,false)]
    [InlineData("Active","supervisor",StaffPermission.ManageCouriers,true)]
    [InlineData("Active","accountant",StaffPermission.ReadFinance,true)]
    [InlineData("Active","accountant",StaffPermission.ApproveSettlement,false)]
    [InlineData("Active","accountant",StaffPermission.ReadCustomers,false)]
    [InlineData("Blocked","administrator",StaffPermission.ManageStaff,false)]
    [InlineData("Active","unknown",StaffPermission.ReadCustomers,false)]
    public void SubroleIsRequired(string status,string subrole,StaffPermission permission,bool expected)
        => Assert.Equal(expected,StaffAccessPolicy.Allows(status,["admin",subrole],permission));

    [Fact]
    public void AdminAudienceAloneAndSubroleAloneDoNotGrantAccess()
    {
        foreach(var permission in Enum.GetValues<StaffPermission>())
        {
            Assert.False(StaffAccessPolicy.Allows("Active",["admin"],permission));
            Assert.False(StaffAccessPolicy.Allows("Active",["administrator"],permission));
        }
    }

    [Fact]
    public void LastActiveAdministratorCannotBeRemoved()
    {
        Assert.False(StaffAccessPolicy.CanRemoveAdministrator(true,1));
        Assert.True(StaffAccessPolicy.CanRemoveAdministrator(true,2));
        Assert.True(StaffAccessPolicy.CanRemoveAdministrator(false,1));
    }

    [Theory]
    [InlineData("  أحمد علي  "," test@example.invalid ",true)]
    [InlineData("أحمد",null,true)]
    [InlineData("",null,false)]
    [InlineData("أحمد","invalid",false)]
    public void ProfileFieldsAreValidated(string name,string? email,bool valid)
        => Assert.Equal(valid,ProfileRules.TryNormalize(name,email,out _,out _));

    [Fact]
    public void PhoneMaskDoesNotExposeEntirePhone()
        => Assert.Equal("+967*****3456",ProfileRules.MaskPhone("+967777123456"));
}
