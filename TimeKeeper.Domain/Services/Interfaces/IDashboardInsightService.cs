using TimeKeeper.Domain.Models.DTOs;

namespace TimeKeeper.Domain.Services.Interfaces;

/// <summary>
///  Provides the dashboard insights for a local date range.
/// </summary>
public interface IDashboardInsightService
{
    /// <summary>
    ///  Gets the at-work total, daily average and per-activity daily series.
    /// </summary>
    /// <param name="startDate">The first local date.</param>
    /// <param name="endDate">The last local date.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The insights.</returns>
    Task<DashboardTimeInsightDto> GetTimeInsightsAsync(DateOnly startDate, DateOnly endDate,
                                                       CancellationToken cancellationToken = default);

    /// <summary>
    ///  Counts activities of a type whose most recent step change is in the range and lands on a step.
    /// </summary>
    /// <param name="startDate">The first local date.</param>
    /// <param name="endDate">The last local date.</param>
    /// <param name="activityTypeName">The activity type name.</param>
    /// <param name="stepName">The workflow step name.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The number of distinct activities.</returns>
    Task<int> GetStepMovementCountAsync(DateOnly startDate, DateOnly endDate, string activityTypeName,
                                        string stepName, CancellationToken cancellationToken = default);
}
