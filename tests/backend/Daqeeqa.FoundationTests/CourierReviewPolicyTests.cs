using Daqeeqa.Domain.Identity;
namespace Daqeeqa.FoundationTests;
public sealed class CourierReviewPolicyTests
{
    [Theory]
    [InlineData("Pending","Rejected",false,true)]
    [InlineData("Pending","Rejected",true,false)]
    [InlineData("Pending","Pending",false,false)]
    [InlineData("Pending","Approved",false,false)]
    [InlineData("Active","Rejected",false,false)]
    [InlineData("Blocked","Rejected",false,false)]
    public void ReopeningRequiresRejectedPendingUnenrolledCourier(string account,string review,bool credential,bool expected)
        =>Assert.Equal(expected,CourierReviewPolicy.CanReopen(account,review,credential));
    [Theory]
    [InlineData("Pending","Pending",false,true)]
    [InlineData("Pending","Pending",true,false)]
    [InlineData("Pending","Rejected",false,false)]
    [InlineData("Pending","Approved",false,false)]
    [InlineData("Active","Pending",false,false)]
    [InlineData("Blocked","Pending",false,false)]
    public void DecisionRequiresPendingReviewAndAccount(string account,string review,bool credential,bool expected)
        =>Assert.Equal(expected,CourierReviewPolicy.CanDecide(account,review,credential));
    [Theory]
    [InlineData("Blocked","Pending",false,true,true)]
    [InlineData("Blocked","Approved",false,true,true)]
    [InlineData("Blocked","Rejected",false,true,true)]
    [InlineData("Blocked","Approved",true,true,false)]
    [InlineData("Blocked","Pending",false,false,false)]
    [InlineData("Active","Pending",false,true,false)]
    [InlineData("Pending","Rejected",false,true,false)]
    [InlineData("Blocked",null,false,true,false)]
    public void RestorePendingNeverActivatesOrChangesAnEnrolledAccount(string account,string? review,bool credential,bool courierOnly,bool expected)
        =>Assert.Equal(expected,CourierReviewPolicy.CanRestorePending(account,review,credential,courierOnly));
}
