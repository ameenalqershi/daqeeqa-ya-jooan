using Daqeeqa.Domain.Catalog;

namespace Daqeeqa.FoundationTests;

public sealed class WeeklyOpeningHoursTests
{
    [Theory]
    [InlineData(539,false)]
    [InlineData(540,true)]
    [InlineData(719,true)]
    [InlineData(720,false)]
    public void SameDayUsesInclusiveStartExclusiveEnd(int minute,bool open)
    {
        Assert.True(WeeklyOpeningHours.TryCreate([new(DayOfWeek.Monday,540,720)],out var hours));
        Assert.Equal(open,hours!.IsOpen(DayOfWeek.Monday,minute));
        Assert.False(hours.IsOpen(DayOfWeek.Tuesday,minute));
    }

    [Theory]
    [InlineData(DayOfWeek.Saturday,1319,false)]
    [InlineData(DayOfWeek.Saturday,1320,true)]
    [InlineData(DayOfWeek.Sunday,0,true)]
    [InlineData(DayOfWeek.Sunday,119,true)]
    [InlineData(DayOfWeek.Sunday,120,false)]
    public void OvernightIntervalCanCrossWeekBoundary(DayOfWeek day,int minute,bool open)
    {
        Assert.True(WeeklyOpeningHours.TryCreate([new(DayOfWeek.Saturday,1320,120)],out var hours));
        Assert.Equal(open,hours!.IsOpen(day,minute));
    }

    [Fact]
    public void RejectsOverlapAcrossMidnightButAllowsAdjacentIntervals()
    {
        Assert.False(WeeklyOpeningHours.TryCreate([new(DayOfWeek.Saturday,1320,120),new(DayOfWeek.Sunday,60,240)],out _));
        Assert.True(WeeklyOpeningHours.TryCreate([new(DayOfWeek.Saturday,1320,120),new(DayOfWeek.Sunday,120,240)],out var hours));
        Assert.True(hours!.IsOpen(DayOfWeek.Sunday,120));
    }

    [Theory]
    [InlineData(-1,120)]
    [InlineData(1440,120)]
    [InlineData(60,1441)]
    [InlineData(60,60)]
    [InlineData(60,-1)]
    public void InvalidIntervalsFailValidation(int start,int end)
        =>Assert.False(WeeklyOpeningHours.TryCreate([new(DayOfWeek.Monday,start,end)],out _));

    [Fact]
    public void FullDayAndClosedScheduleAreExplicit()
    {
        Assert.True(WeeklyOpeningHours.TryCreate([new(DayOfWeek.Monday,0,1440)],out var allDay));
        Assert.True(allDay!.IsOpen(DayOfWeek.Monday,1439));
        Assert.False(allDay.IsOpen(DayOfWeek.Monday,1440));
        Assert.True(WeeklyOpeningHours.TryCreate([],out var closed));
        Assert.False(closed!.IsOpen(DayOfWeek.Monday,0));
    }
}
