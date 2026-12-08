using TimeKeeper.Domain.Models.DTOs;
using TimeKeeper.Domain.Utilities;
using Xunit;

namespace TimeKeeper.Domain.Tests;

public class DashboardInsightCalculatorTests
{
    private static readonly DateOnly Monday = new(2026, 10, 12);

    [Theory]
    [InlineData(40 * 60, 5, 480, "8h")]
    [InlineData(43 * 60, 5, 516, "8h 36m")]
    public void DailyAverageIsRoundedToTheMinuteOverDaysWithEntries(int totalMinutes, int days, int expected, string text)
    {
        var slices = Enumerable.Range(0, days)
            .Select(i => new DashboardTimeSliceDto(Monday.AddDays(i), 1, "A", totalMinutes / days)).ToList();

        var insight = DashboardInsightCalculator.Build(slices, Monday, Monday.AddDays(6));

        Assert.Equal(days, insight.ActiveDayCount);
        Assert.Equal(expected, insight.DailyAverageMinutes);
        Assert.Equal(text, DashboardInsightCalculator.FormatDuration(insight.DailyAverageMinutes));
    }

    [Fact]
    public void DaysWithoutEntriesAreExcludedFromTheAverageButStayOnTheChartAxis()
    {
        var slices = new[] { new DashboardTimeSliceDto(Monday, 1, "A", 120) };

        var insight = DashboardInsightCalculator.Build(slices, Monday, Monday.AddDays(2));

        Assert.Equal(120, insight.DailyAverageMinutes);
        Assert.Equal(3, insight.Days.Count);
        Assert.Equal([120, 0, 0], insight.Series[0].DailyMinutes);
    }

    [Fact]
    public void ChartKeepsTheTopSixActivitiesAndGroupsTheRestAsOther()
    {
        var slices = Enumerable.Range(1, 8).Select(i => new DashboardTimeSliceDto(Monday, i, $"A{i}", i * 10)).ToList();

        var insight = DashboardInsightCalculator.Build(slices, Monday, Monday);

        Assert.Equal(7, insight.Series.Count);
        Assert.Equal("A8", insight.Series[0].Name);
        var other = insight.Series[^1];
        Assert.True(other.IsOther);
        Assert.Equal(10 + 20, other.TotalMinutes);
        Assert.Equal(slices.Sum(s => s.Minutes), insight.Series.Sum(s => s.TotalMinutes));
    }

    [Fact]
    public void EmptyRangeHasNoSeriesAndZeroAverage()
    {
        var insight = DashboardInsightCalculator.Build([], Monday, Monday);

        Assert.Empty(insight.Series);
        Assert.Equal(0, insight.DailyAverageMinutes);
        Assert.Equal("0m", DashboardInsightCalculator.FormatDuration(0));
        Assert.Equal("45m", DashboardInsightCalculator.FormatDuration(45));
    }

    [Theory]
    [InlineData("2026-10-10", "2026-10-10", "2026-10-16")] // Saturday
    [InlineData("2026-10-12", "2026-10-10", "2026-10-16")] // Monday
    [InlineData("2026-10-16", "2026-10-10", "2026-10-16")] // Friday
    [InlineData("2026-10-11", "2026-10-10", "2026-10-16")] // Sunday
    public void ThisWeekRunsSaturdayToFriday(string today, string start, string end)
    {
        var range = DashboardDateRanges.ThisWeek(DateOnly.Parse(today));

        Assert.Equal((DateOnly.Parse(start), DateOnly.Parse(end)), range);
    }

    [Fact]
    public void LastWeekIsTheWeekBeforeThisWeek()
    {
        var range = DashboardDateRanges.LastWeek(new DateOnly(2026, 10, 12));

        Assert.Equal((new DateOnly(2026, 10, 3), new DateOnly(2026, 10, 9)), range);
    }
}
