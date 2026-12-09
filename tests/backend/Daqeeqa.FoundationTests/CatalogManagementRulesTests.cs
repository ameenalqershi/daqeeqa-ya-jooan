using Daqeeqa.Domain.Catalog;
using Daqeeqa.Domain.Identity;

namespace Daqeeqa.FoundationTests;
public sealed class CatalogManagementRulesTests
{
    [Theory]
    [InlineData("777123456","777123456")]
    [InlineData("+967 2-123456","+9672123456")]
    [InlineData("٧٧٧١٢٣٤٥٦","777123456")]
    public void ContactCanBeMobileOrLandline(string input,string expected)
    {
        Assert.True(CatalogManagementRules.TryRestaurant(" مطعم ",input," عدن ","Open",
            [new(DayOfWeek.Saturday,1200,120)],out var name,out var phone,out var address));
        Assert.Equal("مطعم",name);Assert.Equal(expected,phone);Assert.Equal("عدن",address);
    }

    [Theory]
    [InlineData("", "777123456","عدن","Closed")]
    [InlineData("مطعم","abc","عدن","Open")]
    [InlineData("مطعم","777123456","","Open")]
    [InlineData("مطعم","777123456","عدن","Unknown")]
    public void InvalidRestaurantFieldsAreRejected(string name,string phone,string address,string status)
        =>Assert.False(CatalogManagementRules.TryRestaurant(name,phone,address,status,[],out _,out _,out _));

    [Fact]
    public void OverlappingScheduleIsRejected()
        =>Assert.False(CatalogManagementRules.TryRestaurant("مطعم","777123456","عدن","Open",
            [new(DayOfWeek.Saturday,1200,120),new(DayOfWeek.Sunday,60,180)],out _,out _,out _));

    [Theory]
    [InlineData("Active","administrator",true)]
    [InlineData("Active","supervisor",false)]
    [InlineData("Active","accountant",false)]
    [InlineData("Active","support",false)]
    [InlineData("Blocked","administrator",false)]
    public void CatalogAdministrationIsAdministratorOnly(string status,string role,bool expected)
        =>Assert.Equal(expected,StaffAccessPolicy.Allows(status,["admin",role],StaffPermission.ManageCatalog));

    [Theory]
    [InlineData("بيتزا",0,true)]
    [InlineData("",0,false)]
    [InlineData("بيتزا",-1,false)]
    [InlineData("بيتزا",100001,false)]
    public void CategoryValidation(string name,int order,bool expected)
        =>Assert.Equal(expected,CatalogManagementRules.TryCategory(name,order,out _));
}
