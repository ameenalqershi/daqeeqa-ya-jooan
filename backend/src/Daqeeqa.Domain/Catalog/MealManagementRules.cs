namespace Daqeeqa.Domain.Catalog;

public sealed record OptionEdit(Guid? Id,string Name,long AmountMinor,bool IsAvailable);
public sealed record OptionGroupEdit(Guid? Id,string Name,int MinSelections,int MaxSelections,IReadOnlyList<OptionEdit> Options);
public sealed record MealEdit(Guid CategoryId,string Name,string? Description,long AmountMinor,bool IsAvailable,IReadOnlyList<OptionGroupEdit> Groups);

public static class MealManagementRules
{
    public const int MaxGroups=20;
    public const int MaxOptionsPerGroup=20;
    public static bool ValidName(string? name)=>name is not null&&name.Trim().Length is >0 and <=160&&!name.Any(char.IsControl);

    public static bool IsValid(MealEdit? edit)
    {
        if(edit is null||edit.CategoryId==Guid.Empty||!ValidName(edit.Name)||edit.AmountMinor<0
           ||(edit.Description is not null&&(edit.Description.Length>2000||edit.Description.Any(c=>char.IsControl(c)&&c is not ('\n' or '\r' or '\t'))))
           ||edit.Groups is null||edit.Groups.Count>MaxGroups)return false;
        var groupIds=new HashSet<Guid>();
        var optionIds=new HashSet<Guid>();
        foreach(var g in edit.Groups)
        {
            if(g is null||!ValidName(g.Name)||g.Options is null||g.Options.Count>MaxOptionsPerGroup
               ||g.MinSelections<0||g.MaxSelections<g.MinSelections||g.MaxSelections>g.Options.Count
               ||(g.Id.HasValue&&(g.Id==Guid.Empty||!groupIds.Add(g.Id.Value))))return false;
            foreach(var o in g.Options)
                if(o is null||!ValidName(o.Name)||o.AmountMinor<0
                   ||(o.Id.HasValue&&(o.Id==Guid.Empty||!optionIds.Add(o.Id.Value))))return false;
        }
        return true;
    }

    // Existing identities may never be removed or moved between groups. The caller can retire an option.
    public static bool PreservesIdentities(MealEdit edit,IReadOnlyCollection<OptionGroup> groups,IReadOnlyCollection<MealOption> options)
    {
        if(!IsValid(edit))return false;
        var oldGroups=groups.ToDictionary(x=>x.Id);
        var oldOptions=options.ToDictionary(x=>x.Id);
        var seenGroups=new HashSet<Guid>();
        var seenOptions=new HashSet<Guid>();
        foreach(var g in edit.Groups)
        {
            if(g.Id is Guid gid&&(!oldGroups.ContainsKey(gid)||!seenGroups.Add(gid)))return false;
            foreach(var o in g.Options)
            {
                if(o.Id is not Guid oid)continue;
                if(g.Id is null||!oldOptions.TryGetValue(oid,out var old)||old.OptionGroupId!=g.Id.Value||!seenOptions.Add(oid))return false;
            }
        }
        return seenGroups.Count==oldGroups.Count&&seenOptions.Count==oldOptions.Count;
    }
}
