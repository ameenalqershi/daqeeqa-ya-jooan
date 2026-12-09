namespace Daqeeqa.Domain.Catalog;

public static class CatalogManagementRules
{
    public static bool TryRestaurant(string? name,string? phone,string? address,string? status,
        IReadOnlyCollection<OpeningInterval>? intervals,out string normalizedName,out string normalizedPhone,out string normalizedAddress)
    {
        normalizedName=name?.Trim()??"";
        normalizedAddress=address?.Trim()??"";
        normalizedPhone="";
        return ValidText(name,normalizedName,160)&&ValidText(address,normalizedAddress,300)
            &&TryContact(phone,out normalizedPhone)
            &&status is ("Open" or "Closed")&&intervals is not null&&intervals.Count<=56
            &&WeeklyOpeningHours.TryCreate(intervals,out _);
    }

    public static bool TryCategory(string? name,int sortOrder,out string normalizedName)
    {
        normalizedName=name?.Trim()??"";
        return ValidText(name,normalizedName,160)&&sortOrder is >=0 and <=100000;
    }

    private static bool TryContact(string? input,out string normalized)
    {
        normalized="";
        if(input is null||input.Length>32||input.Any(char.IsControl))return false;
        var value=string.Concat(input.Trim().Where(c=>c is not (' ' or '-' or '(' or ')')).Select(c=>c switch
        {
            >= '\u0660' and <= '\u0669'=>(char)('0'+c-'\u0660'),
            >= '\u06f0' and <= '\u06f9'=>(char)('0'+c-'\u06f0'),
            _=>c
        }));
        var digits=value.StartsWith('+')?value[1..]:value;
        if(digits.Length is <7 or >15||!digits.All(char.IsAsciiDigit))return false;
        normalized=value;
        return true;
    }

    private static bool ValidText(string? original,string normalized,int max)
        =>original is not null&&normalized.Length>0&&normalized.Length<=max&&!original.Any(char.IsControl);
}
