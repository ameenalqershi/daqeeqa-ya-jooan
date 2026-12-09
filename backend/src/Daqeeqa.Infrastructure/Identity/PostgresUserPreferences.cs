using System.Globalization;
using Daqeeqa.Application.Identity;
using Daqeeqa.Domain.Identity;
using Daqeeqa.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Daqeeqa.Infrastructure.Identity;

public sealed class PostgresUserPreferences(DaqeeqaDbContext db):IUserPreferences
{
    private static string Version(UserPreference row)=>row.Version.ToString(CultureInfo.InvariantCulture);
    private static UserPreferences View(UserPreference? row,AuthAudience audience)
        =>row is null?new("ar",true,false,audience==AuthAudience.Courier?false:null,"initial")
            :new(row.Language,row.NotificationsEnabled,row.ReduceMotion,row.LocationEnabled,Version(row));
    private Task<bool> Eligible(SessionPrincipal principal,CancellationToken ct)
    {
        var role=AudiencePolicy.RoleCode(principal.Audience);
        return (from u in db.Set<User>() join m in db.Set<UserRole>() on u.Id equals m.UserId
                join r in db.Set<Role>() on m.RoleId equals r.Id
                where u.Id==principal.UserId&&u.Status=="Active"&&r.Code==role select u.Id).AnyAsync(ct);
    }
    private Task<UserPreference?> Find(SessionPrincipal principal,CancellationToken ct)
        =>db.Set<UserPreference>().SingleOrDefaultAsync(p=>p.UserId==principal.UserId&&p.Audience==principal.Audience,ct);
    public async Task<PreferencesResult> GetAsync(SessionPrincipal principal,CancellationToken ct)
    {
        if(!UserPreference.Supports(principal.Audience)||!await Eligible(principal,ct))return new(ProfileOutcome.Forbidden);
        return new(ProfileOutcome.Updated,View(await Find(principal,ct),principal.Audience));
    }
    public async Task<PreferencesResult> UpdateAsync(SessionPrincipal principal,string language,bool notifications,bool reduceMotion,bool? location,string version,CancellationToken ct)
    {
        if(!UserPreference.Supports(principal.Audience))return new(ProfileOutcome.Forbidden);
        if(!UserPreference.IsValid(principal.Audience,language,location)||string.IsNullOrWhiteSpace(version))return new(ProfileOutcome.Invalid);
        await using var tx=await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted,ct);
        await IdentityWriteLocks.User(db,principal.UserId,ct);
        if(!await Eligible(principal,ct))return new(ProfileOutcome.Forbidden);
        var row=await Find(principal,ct);
        if(View(row,principal.Audience).Version!=version)return new(ProfileOutcome.Conflict);
        if(row is null){row=new(principal.UserId,principal.Audience);db.Add(row);}
        if(!row.TryUpdate(language,notifications,reduceMotion,location))return new(ProfileOutcome.Invalid);
        try{await db.SaveChangesAsync(ct);}catch(DbUpdateConcurrencyException){return new(ProfileOutcome.Conflict);}
        await tx.CommitAsync(ct);
        return new(ProfileOutcome.Updated,View(row,principal.Audience));
    }
}
