namespace Daqeeqa.Domain.Identity;

public static class CourierReviewPolicy
{
    public static bool CanDecide(string? accountStatus,string? reviewStatus,bool hasCredential)
        =>accountStatus=="Pending"&&reviewStatus=="Pending"&&!hasCredential;

    public static bool CanReopen(string? accountStatus,string? reviewStatus,bool hasCredential)
        =>accountStatus=="Pending"&&reviewStatus=="Rejected"&&!hasCredential;
}
