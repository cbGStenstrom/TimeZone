using System.Text.Json;
using System.Text.Json.Serialization;
using MediatR;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TimeKeeper.Domain.Models.DTOs;
using TimeKeeper.Domain.Queries;
using TimeKeeper.Domain.Services.Interfaces;
using TimeKeeper.Domain.Utilities;

namespace TimeKeeper.Domain.Services;

/// <summary>
///  Summarizes time entries and asks a language model for insights and stand-up notes.
/// </summary>
/// <remarks>
///  Failures (disabled, missing key, timeout, HTTP error, malformed JSON) never throw; a failed
///  <see cref="ActivityInsightResultDto"/> is returned and the cause is logged. Caller
///  cancellation is propagated.
/// </remarks>
public class ActivityInsightService : IActivityInsightService
{
    #region constants

    /// <summary>
    ///  The number of days before today searched for the previous workday.
    /// </summary>
    private const int PreviousWorkdayLookbackDays = 14;

    /// <summary>
    ///  The fixed system prompt.
    /// </summary>
    public const string SystemPrompt =
        "You are a time-tracking analyst. Reply with a single JSON object only, no prose and no " +
        "markdown. Use only the data supplied by the user; never invent projects, work items or " +
        "numbers. Durations are in minutes. Schema: {\"headline\": string, \"insights\": " +
        "[{\"category\": string, \"title\": string, \"detail\": string, \"severity\": " +
        "\"info\"|\"warning\"|\"critical\"}], \"recommendations\": [string], \"standUp\": " +
        "{\"previousWorkdayNotes\": [string], \"todayNotes\": [string]}}. Omit standUp content " +
        "(use empty arrays) unless stand-up notes are requested.";

    /// <summary>
    ///  Log message templates.
    /// </summary>
    private static class LogMessages
    {
        /// <summary>
        ///  Logged when the service is disabled or has no key.
        /// </summary>
        public const string NotConfigured = "Activity insights skipped: {Reason}.";

        /// <summary>
        ///  Logged when a model call or parse fails.
        /// </summary>
        public const string RequestFailed = "Activity insight request to {Provider} failed.";
    }

    #endregion constants

    #region dependencies

    /// <summary>
    ///  Gets the LLM client.
    /// </summary>
    private ILlmClient Llm { get; }

    /// <summary>
    ///  Gets the logger.
    /// </summary>
    private ILogger<ActivityInsightService> Logger { get; }

    /// <summary>
    ///  Gets the mediator.
    /// </summary>
    private IMediator Mediator { get; }

    /// <summary>
    ///  Gets the settings.
    /// </summary>
    private ActivityInsightOptions Options { get; }

    #endregion dependencies

    #region ctor

    /// <summary>
    ///  Initializes a new instance of the <see cref="ActivityInsightService"/> class.
    /// </summary>
    /// <param name="options">The service dependencies.</param>
    public ActivityInsightService(ActivityInsightServiceOptions options)
    {
        this.Mediator = options.Mediator;
        this.Llm = options.LlmClient;
        this.Options = options.Options.Value;
        this.Logger = options.Logger;
    }

    #endregion ctor

    #region data

    /// <inheritdoc />
    public async Task<ActivityInsightResultDto> GetInsightsAsync(DateOnly startDate, DateOnly endDate,
                                                                 CancellationToken cancellationToken = default)
    {
        ActivityInsightResultDto? blocked = this.CheckConfiguration();
        if (blocked != null) return blocked;

        try
        {
            ActivityInsightSummaryDto summary = await this.GetSummaryAsync(startDate, endDate, cancellationToken);
            string prompt = Serialize(new { focus = "overall time usage", summary });
            return await this.CompleteAsync(prompt, null, cancellationToken);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            return this.Fail(ex);
        }
    }

    /// <inheritdoc />
    public async Task<ActivityInsightResultDto> GetStandUpNotesAsync(DateOnly today,
                                                                     CancellationToken cancellationToken = default)
    {
        ActivityInsightResultDto? blocked = this.CheckConfiguration();
        if (blocked != null) return blocked;

        try
        {
            ActivityInsightSummaryDto lookback = await this.GetSummaryAsync(
                today.AddDays(-PreviousWorkdayLookbackDays), today.AddDays(-1), cancellationToken);
            DateOnly? previous = ResolvePreviousWorkday(today, lookback.DailyTotals);

            ActivityInsightSummaryDto? previousSummary = previous is null ? null :
                await this.GetSummaryAsync(previous.Value, previous.Value, cancellationToken);
            ActivityInsightSummaryDto todaySummary = await this.GetSummaryAsync(today, today, cancellationToken);

            string prompt = Serialize(new
            {
                focus = "daily stand-up notes: what was done on the previous workday and the plan for today",
                previousWorkday = previous,
                previousWorkdaySummary = previousSummary,
                today,
                todaySummary
            });
            return await this.CompleteAsync(prompt, new ActivityInsightStandUpDto { PreviousWorkday = previous },
                                            cancellationToken);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            return this.Fail(ex);
        }
    }

    /// <inheritdoc />
    public async Task<ActivityInsightSummaryDto> GetSummaryAsync(DateOnly startDate, DateOnly endDate,
                                                                 CancellationToken cancellationToken = default)
    {
        int maxItems = Math.Max(0, this.Options.MaxWorkItems);
        int maxAccomplishments = Math.Max(0, this.Options.MaxAccomplishments);
        bool include = this.Options.IncludeAccomplishments;

        ActivityInsightSummaryDto summary = await this.Mediator.Send(
            new GetActivityInsightSummary(startDate.GetStartOfDay(), endDate.GetEndOfDay(), maxItems,
                                          maxAccomplishments, include, this.Options.NonWorkActivityTypeNames),
            cancellationToken);

        // WHAT: Re-apply the caps and the accomplishment opt-in to whatever the query returned.
        // WHY:  The prompt size and the data-sharing decision must not depend on the data source.
        summary.TopWorkItems = summary.TopWorkItems.Take(maxItems).ToList();
        summary.Accomplishments = include ? summary.Accomplishments.Take(maxAccomplishments).ToList() : [];
        return summary;
    }

    /// <summary>
    ///  Finds the most recent day before <paramref name="today"/> with real work, skipping weekends
    ///  and days with only PTO or holiday time.
    /// </summary>
    /// <param name="today">The local date treated as today.</param>
    /// <param name="dailyTotals">The daily totals to search.</param>
    /// <returns>The previous workday, or null when none exists.</returns>
    public static DateOnly? ResolvePreviousWorkday(DateOnly today, IEnumerable<ActivityInsightDailyTotalDto> dailyTotals)
    {
        return dailyTotals
            .Where(d => d.Date < today && d.WorkMinutes > 0 &&
                        d.Date.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday))
            .Select(d => (DateOnly?)d.Date)
            .Max();
    }

    #endregion data

    #region private

    /// <summary>
    ///  Returns a failed result when the feature is disabled or unconfigured.
    /// </summary>
    /// <returns>A failed result, or null when the call may proceed.</returns>
    private ActivityInsightResultDto? CheckConfiguration()
    {
        string? reason = null;
        if (!this.Options.Enabled) reason = "Activity insights are disabled.";
        else if (string.IsNullOrWhiteSpace(this.Options.ApiKey)) reason = "No API key is configured.";

        if (reason == null) return null;

        this.Logger.LogInformation(LogMessages.NotConfigured, reason);
        return new ActivityInsightResultDto { ErrorMessage = reason, GeneratedUtc = DateTime.UtcNow, Model = this.Options.Model };
    }

    /// <summary>
    ///  Calls the model and maps its JSON reply.
    /// </summary>
    /// <param name="userPrompt">The user prompt.</param>
    /// <param name="standUp">Stand-up seed, or null when not requested.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The mapped result.</returns>
    private async Task<ActivityInsightResultDto> CompleteAsync(string userPrompt, ActivityInsightStandUpDto? standUp,
                                                               CancellationToken cancellationToken)
    {
        string json = await this.Llm.GetJsonCompletionAsync(SystemPrompt, userPrompt, cancellationToken);
        LlmReply reply = JsonSerializer.Deserialize<LlmReply>(StripFences(json), JsonOptions)
                         ?? throw new JsonException("The model reply was empty.");

        var result = new ActivityInsightResultDto
        {
            Success = true,
            GeneratedUtc = DateTime.UtcNow,
            Model = this.Llm.ModelName,
            Headline = reply.Headline ?? string.Empty,
            Insights = reply.Insights ?? [],
            Recommendations = reply.Recommendations ?? [],
            StandUp = standUp
        };

        if (standUp != null)
        {
            standUp.PreviousWorkdayNotes = reply.StandUp?.PreviousWorkdayNotes ?? [];
            standUp.TodayNotes = reply.StandUp?.TodayNotes ?? [];
        }

        return result;
    }

    /// <summary>
    ///  Logs the exception and returns a failed result.
    /// </summary>
    /// <param name="ex">The exception.</param>
    /// <returns>The failed result.</returns>
    private ActivityInsightResultDto Fail(Exception ex)
    {
        this.Logger.LogWarning(ex, LogMessages.RequestFailed, this.Options.Provider);
        return new ActivityInsightResultDto
        {
            ErrorMessage = $"Insights are unavailable: {ex.Message}",
            GeneratedUtc = DateTime.UtcNow,
            Model = this.Options.Model
        };
    }

    /// <summary>
    ///  Serializes a prompt payload.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns>The JSON text.</returns>
    private static string Serialize(object value) => JsonSerializer.Serialize(value, JsonOptions);

    /// <summary>
    ///  Removes a markdown code fence some models add around JSON.
    /// </summary>
    /// <param name="text">The reply text.</param>
    /// <returns>The unfenced text.</returns>
    private static string StripFences(string text)
    {
        string trimmed = text.Trim();
        if (!trimmed.StartsWith("```")) return trimmed;

        int firstBreak = trimmed.IndexOf('\n');
        int lastFence = trimmed.LastIndexOf("```", StringComparison.Ordinal);
        return firstBreak >= 0 && lastFence > firstBreak ? trimmed[firstBreak..lastFence].Trim() : trimmed;
    }

    /// <summary>
    ///  Gets the JSON options shared by prompt and reply handling.
    /// </summary>
    private static JsonSerializerOptions JsonOptions { get; } = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    /// <summary>
    ///  Model reply schema.
    /// </summary>
    private sealed class LlmReply
    {
        /// <summary>
        ///  Gets or sets the headline.
        /// </summary>
        public string? Headline { get; set; }

        /// <summary>
        ///  Gets or sets the insights.
        /// </summary>
        public List<ActivityInsightItemDto>? Insights { get; set; }

        /// <summary>
        ///  Gets or sets the recommendations.
        /// </summary>
        public List<string>? Recommendations { get; set; }

        /// <summary>
        ///  Gets or sets the stand-up notes.
        /// </summary>
        public LlmStandUp? StandUp { get; set; }
    }

    /// <summary>
    ///  Model reply stand-up schema.
    /// </summary>
    private sealed class LlmStandUp
    {
        /// <summary>
        ///  Gets or sets the previous workday notes.
        /// </summary>
        public List<string>? PreviousWorkdayNotes { get; set; }

        /// <summary>
        ///  Gets or sets the notes for today.
        /// </summary>
        public List<string>? TodayNotes { get; set; }
    }

    #endregion private
}

/// <summary>
///  Dependencies for <see cref="ActivityInsightService"/>.
/// </summary>
/// <param name="Mediator">The mediator.</param>
/// <param name="LlmClient">The language model client.</param>
/// <param name="Options">The settings.</param>
/// <param name="Logger">The logger.</param>
public record ActivityInsightServiceOptions(IMediator Mediator, ILlmClient LlmClient,
                                            IOptions<ActivityInsightOptions> Options,
                                            ILogger<ActivityInsightService> Logger);
