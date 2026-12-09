namespace Daqeeqa.Domain.Identity;

public static class CourierReviewPolicy
{
    public static bool CanDecide(string? accountStatus,string? reviewStatus,bool hasCredential)
        =>accountStatus=="Pending"&&reviewStatus=="Pending"&&!hasCredential;

    public static bool CanReopen(string? accountStatus,string? reviewStatus,bool hasCredential)
        =>accountStatus=="Pending"&&reviewStatus=="Rejected"&&!hasCredential;
    public static bool CanRestorePending(string? accountStatus,string? reviewStatus,bool hasCredential,bool courierOnly)
        =>accountStatus=="Blocked"&&reviewStatus is ("Pending" or "Rejected" or "Approved")&&!hasCredential&&courierOnly;
}
