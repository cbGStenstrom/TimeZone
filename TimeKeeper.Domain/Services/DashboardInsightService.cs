using MediatR;
using TimeKeeper.Domain.Models.DTOs;
using TimeKeeper.Domain.Queries;
using TimeKeeper.Domain.Services.Interfaces;
using TimeKeeper.Domain.Utilities;

namespace TimeKeeper.Domain.Services;

/// <summary>
///  Provides the dashboard insights for a local date range.
/// </summary>
/// <param name="mediator">The mediator.</param>
public class DashboardInsightService(IMediator mediator) : IDashboardInsightService
{
    #region data

    /// <inheritdoc />
    public async Task<int> GetStepMovementCountAsync(DateOnly startDate, DateOnly endDate, string activityTypeName,
                                                     string stepName, CancellationToken cancellationToken = default)
        => await mediator.Send(new GetStepMovementCount(startDate, endDate, activityTypeName, stepName),
                               cancellationToken);

    /// <inheritdoc />
    public async Task<DashboardTimeInsightDto> GetTimeInsightsAsync(DateOnly startDate, DateOnly endDate,
                                                                    CancellationToken cancellationToken = default)
    {
        List<DashboardTimeSliceDto> slices = await mediator.Send(new GetDashboardTimeSlices(startDate, endDate),
                                                                 cancellationToken);
        return DashboardInsightCalculator.Build(slices, startDate, endDate);
    }

    #endregion data
}
