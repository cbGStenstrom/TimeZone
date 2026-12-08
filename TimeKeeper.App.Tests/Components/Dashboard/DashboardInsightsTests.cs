using Bunit;
using Microsoft.Extensions.DependencyInjection;
using TimeKeeper.App.Components.Dashboard;
using TimeKeeper.Domain.Models.DTOs;
using TimeKeeper.Domain.Services.Interfaces;
using TimeKeeper.Domain.Utilities;
using Xunit;

namespace TimeKeeper.App.Tests.Components.Dashboard;

public class DashboardInsightsTests
{
    private static readonly DateOnly Monday = new(2026, 10, 12);

    [Fact]
    public void StepMovementTileShowsCountForItsTypeAndStep()
    {
        using var context = CreateContext(out var service);

        var cut = context.Render<WorkflowStepMovementTile>(p => p
            .Add(x => x.ActivityType, "Feature")
            .Add(x => x.StepName, "In Review")
            .Add(x => x.DateRangeStart, Monday)
            .Add(x => x.DateRangeEnd, Monday.AddDays(4)));

        Assert.Contains("In Review", cut.Markup);
        Assert.Contains(">2<", cut.Markup);
        Assert.Equal(("Feature", "In Review", Monday, Monday.AddDays(4)), service.StepCalls.Single());
    }

    [Fact]
    public void DailyAverageTileIsHiddenForASingleDayAndShownForARange()
    {
        using var context = CreateContext(out _);

        var single = context.Render<DashboardInsightsComponent>(p => p
            .Add(x => x.DateRangeStart, Monday).Add(x => x.DateRangeEnd, Monday));
        var range = context.Render<DashboardInsightsComponent>(p => p
            .Add(x => x.DateRangeStart, Monday).Add(x => x.DateRangeEnd, Monday.AddDays(4)));

        Assert.DoesNotContain("Daily average", single.Markup, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Daily average", range.Markup, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("8h 36m", range.Markup);
    }

    [Fact]
    public void DashboardRendersFourStepTilesAndTheChartLegend()
    {
        using var context = CreateContext(out _);

        var cut = context.Render<DashboardInsightsComponent>(p => p
            .Add(x => x.DateRangeStart, Monday).Add(x => x.DateRangeEnd, Monday.AddDays(4)));

        Assert.Equal(4, cut.FindComponents<WorkflowStepMovementTile>().Count);
        Assert.Contains("JCAM-1 Alpha", cut.Markup);
    }

    [Fact]
    public void QuoteTileShowsTheQuote()
    {
        using var context = CreateContext(out _);

        var cut = context.Render<QuoteTile>(p => p.Add(x => x.Quote, "Progress lives in the details."));

        Assert.Contains("Progress lives in the details.", cut.Markup);
    }

    [Fact]
    public void QuoteCatalogPicksAStableQuotePerDate()
    {
        Assert.Equal(QuoteCatalog.ForDate(Monday), QuoteCatalog.ForDate(Monday));
        Assert.Contains(QuoteCatalog.ForDate(Monday), QuoteCatalog.Quotes);
    }

    private static BunitContext CreateContext(out InsightServiceDouble service)
    {
        var context = new BunitContext();
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        service = new InsightServiceDouble();
        context.Services.AddSingleton<IDashboardInsightService>(service);
        context.Services.AddScoped<Radzen.TooltipService>();
        // RadzenChart measures itself through JS, which bUnit cannot provide.
        context.ComponentFactories.AddStub<Radzen.Blazor.RadzenChart>();
        return context;
    }

    private sealed class InsightServiceDouble : IDashboardInsightService
    {
        public List<(string Type, string Step, DateOnly Start, DateOnly End)> StepCalls { get; } = [];

        public Task<int> GetStepMovementCountAsync(DateOnly startDate, DateOnly endDate, string activityTypeName,
                                                   string stepName, CancellationToken cancellationToken = default)
        {
            this.StepCalls.Add((activityTypeName, stepName, startDate, endDate));
            return Task.FromResult(2);
        }

        public Task<DashboardTimeInsightDto> GetTimeInsightsAsync(DateOnly startDate, DateOnly endDate,
                                                                  CancellationToken cancellationToken = default)
        {
            var days = DashboardInsightCalculator.GetDays(startDate, endDate);
            var slices = days.Select(d => new DashboardTimeSliceDto(d, 1, "JCAM-1 Alpha", 43 * 60 / days.Count)).ToList();
            return Task.FromResult(DashboardInsightCalculator.Build(slices, startDate, endDate));
        }
    }
}
