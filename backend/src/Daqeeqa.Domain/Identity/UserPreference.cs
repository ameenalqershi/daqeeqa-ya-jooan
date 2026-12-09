namespace Daqeeqa.Domain.Identity;

public sealed class UserPreference
{
    private UserPreference() { }
    public UserPreference(Guid userId,AuthAudience audience)
    {
        if(userId==Guid.Empty||!Supports(audience))throw new ArgumentException("Invalid preference owner.");
        UserId=userId;Audience=audience;
    }
    public Guid Id {get;private set;}=Guid.NewGuid();
    public Guid UserId {get;private set;}
    public AuthAudience Audience {get;private set;}
    public uint Version {get;private set;}
    public string Language {get;private set;}="ar";
    public bool NotificationsEnabled {get;private set;}=true;
    public bool ReduceMotion {get;private set;}
    public bool? LocationEnabled {get;private set;}
    public static bool Supports(AuthAudience audience)=>audience is AuthAudience.Customer or AuthAudience.Courier;
    public static bool IsValid(AuthAudience audience,string? language,bool? location)
        =>Supports(audience)&&language=="ar"&&(audience==AuthAudience.Courier?location.HasValue:!location.HasValue);
    public bool TryUpdate(string? language,bool notifications,bool reduceMotion,bool? location)
    {
        if(!IsValid(Audience,language,location))return false;
        Language=language!;NotificationsEnabled=notifications;ReduceMotion=reduceMotion;LocationEnabled=location;
        return true;
    }
}
