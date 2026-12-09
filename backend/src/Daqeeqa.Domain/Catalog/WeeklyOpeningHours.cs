namespace Daqeeqa.Domain.Catalog;

/// <summary>Local wall-clock interval. End is exclusive; 1440 represents the end of the local day.</summary>
public readonly record struct OpeningInterval(DayOfWeek Day,int StartMinute,int EndMinute)
{
    public bool IsValid=>Enum.IsDefined(Day)&&StartMinute is >=0 and <1440
        &&EndMinute is >=0 and <=1440&&StartMinute!=EndMinute;
}

public sealed class WeeklyOpeningHours
{
    private readonly (int Start,int End)[] intervals;
    private const int MinutesPerDay=1440;
    private const int MinutesPerWeek=7*MinutesPerDay;
    private WeeklyOpeningHours((int,int)[] intervals)=>this.intervals=intervals;

    public static bool TryCreate(IEnumerable<OpeningInterval> source,out WeeklyOpeningHours? schedule)
    {
        ArgumentNullException.ThrowIfNull(source);
        schedule=null;
        var segments=new List<(int Start,int End)>();
        foreach(var item in source)
        {
            if(!item.IsValid)return false;
            var start=(int)item.Day*MinutesPerDay+item.StartMinute;
            var end=(int)item.Day*MinutesPerDay+item.EndMinute;
            if(item.EndMinute<item.StartMinute)end+=MinutesPerDay;
            if(end>MinutesPerWeek)
            {
                segments.Add((start,MinutesPerWeek));
                segments.Add((0,end-MinutesPerWeek));
            }
            else segments.Add((start,end));
        }
        var sorted=segments.OrderBy(x=>x.Start).ThenBy(x=>x.End).ToArray();
        for(var i=1;i<sorted.Length;i++)
            if(sorted[i].Start<sorted[i-1].End)return false;
        schedule=new(sorted);
        return true;
    }

    public bool IsOpen(DayOfWeek localDay,int localMinute)
    {
        if(!Enum.IsDefined(localDay)||localMinute is <0 or >=MinutesPerDay)return false;
        var minute=(int)localDay*MinutesPerDay+localMinute;
        return intervals.Any(x=>x.Start<=minute&&minute<x.End);
    }
}
