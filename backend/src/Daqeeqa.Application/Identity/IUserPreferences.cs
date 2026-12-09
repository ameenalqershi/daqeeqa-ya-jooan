namespace Daqeeqa.Application.Identity;

public sealed record UserPreferences(string Language,bool NotificationsEnabled,bool ReduceMotion,bool? LocationEnabled,string Version);
public sealed record PreferencesResult(ProfileOutcome Outcome,UserPreferences? Preferences=null);
public interface IUserPreferences
{
    Task<PreferencesResult> GetAsync(SessionPrincipal principal,CancellationToken ct);
    Task<PreferencesResult> UpdateAsync(SessionPrincipal principal,string language,bool notifications,bool reduceMotion,bool? location,string version,CancellationToken ct);
}
