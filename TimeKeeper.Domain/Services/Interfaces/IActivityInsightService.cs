using TimeKeeper.Domain.Models.DTOs;

namespace TimeKeeper.Domain.Services.Interfaces;

/// <summary>
///  Summarizes time entries and asks a language model for insights and stand-up notes.
/// </summary>
public interface IActivityInsightService
{
    /// <summary>
    ///  Builds the summary sent to the model for the inclusive local date range.
    /// </summary>
    /// <param name="startDate">The first local date.</param>
    /// <param name="endDate">The last local date.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The summary in precise minutes.</returns>
    Task<ActivityInsightSummaryDto> GetSummaryAsync(DateOnly startDate, DateOnly endDate,
                                                    CancellationToken cancellationToken = default);

    /// <summary>
    ///  Generates insights and recommendations for the inclusive local date range.
    /// </summary>
    /// <param name="startDate">The first local date.</param>
    /// <param name="endDate">The last local date.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A result that never throws; check <c>Success</c>.</returns>
    Task<ActivityInsightResultDto> GetInsightsAsync(DateOnly startDate, DateOnly endDate,
                                                    CancellationToken cancellationToken = default);

    /// <summary>
    ///  Generates stand-up notes for the previous workday and today.
    /// </summary>
    /// <param name="today">The local date treated as today.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A result that never throws; check <c>Success</c>.</returns>
    Task<ActivityInsightResultDto> GetStandUpNotesAsync(DateOnly today,
                                                        CancellationToken cancellationToken = default);
}
