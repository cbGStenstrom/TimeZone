using Microsoft.AspNetCore.Components;
using TimeKeeper.App.Api.Utilities;
using TimeKeeper.Domain.Models;

namespace TimeKeeper.App.Components.MyDay;

/// <summary>
///  Represents a UI card component for the current activity and its active time entry.
/// </summary>
public partial class CurrentActivityCardComponent : ComponentBase, IDisposable
{
    #region parameters

    /// <summary>
    ///  Gets or sets the active time entry.
    /// </summary>
    [Parameter]
    public TimeEntry? ActiveTimeEntry { get; set; }

    /// <summary>
    ///  Gets or sets the independent Stop action callback.
    /// </summary>
    [Parameter]
    public EventCallback<TimeEntry?> OnStopActivityClick { get; set; }

    /// <summary>
    ///  Gets or sets the independent Switch action callback.
    /// </summary>
    [Parameter]
    public EventCallback<TimeEntry?> OnSwitchActivityClick { get; set; }

    /// <summary>
    ///  Gets or sets the width of the component.
    /// </summary>
    [Parameter]
    public string Width { get; set; } = "100%";

    #endregion parameters

    #region properties

    /// <summary>
    ///  Gets the formatted elapsed time since the active entry started.
    /// </summary>
    private string ElapsedTimeDisplay => FormatElapsedTime(this.ActiveTimeEntry?.StartWork);

    /// <summary>
    ///  Gets the Stop control identity.
    /// </summary>
    private string StopButtonId { get; } = StringUtilities.CreateControlId();

    /// <summary>
    ///  Gets the Switch control identity.
    /// </summary>
    private string SwitchButtonId { get; } = StringUtilities.CreateControlId();

    #endregion properties

    #region fields

    private bool _disposed;
    private Timer? _timer;

    #endregion fields

    #region lifecycle

    /// <summary>
    ///  Releases the active elapsed-time timer when the component is disposed.
    /// </summary>
    public void Dispose()
    {
        if (this._disposed)
        {
            return;
        }

        this._disposed = true;
        this.StopTimer();
    }

    /// <summary>
    ///  Starts or stops the live elapsed-time timer based on the current active entry.
    /// </summary>
    protected override void OnParametersSet()
    {
        base.OnParametersSet();

        if (this.ActiveTimeEntry?.StartWork.HasValue == true)
        {
            this.StartTimer();
        }
        else
        {
            this.StopTimer();
        }
    }

    #endregion lifecycle

    #region event handlers

    /// <summary>
    ///  Delivers the active entry to the Stop workflow.
    /// </summary>
    /// <param name="timeEntry">The rendered active entry.</param>
    /// <returns>The callback task.</returns>
    private async Task Stop_OnClick(TimeEntry? timeEntry)
    {
        await this.OnStopActivityClick.InvokeAsync(timeEntry);
    }

    #endregion event handlers

    #region private

    /// <summary>
    ///  Formats the elapsed time from a start timestamp as a time string in `HH:mm:ss` format.
    /// </summary>
    /// <remarks>
    ///  Uses the current local time (`DateTime.Now`) for the calculation and clamps negative elapsed
    ///  values to zero.</remarks>
    /// <param name="startWork">
    ///  Start timestamp used to calculate elapsed time. If `null`, returns zero elapsed time.</param>
    /// <returns>
    ///  A formatted elapsed-time string. Returns `"00:00:00"` when `startWork` is `null` or when 
    ///  the calculated elapsed time is negative.</returns>
    private static string FormatElapsedTime(DateTime? startWork)
    {
        if (!startWork.HasValue)
        {
            return "00:00:00";
        }

        TimeSpan elapsed = DateTime.Now - startWork.Value;
        if (elapsed < TimeSpan.Zero)
        {
            elapsed = TimeSpan.Zero;
        }

        int totalHours = (int)elapsed.TotalHours;
        return $"{totalHours:D2}:{elapsed.Minutes:D2}:{elapsed.Seconds:D2}";
    }

    /// <summary>
    ///  Starts a periodic timer that invokes <c>Timer_OnTick</c> every second.
    /// </summary>
    /// <remarks>
    ///  No action is taken when the instance is disposed or when the timer has already been
    ///  created.</remarks>
    private void StartTimer()
    {
        // WHAT: The timer is only started if the component is not disposed and the timer has not
        //  already been created.
        if (this._disposed || this._timer != null)
        {
            return;
        }

        // WHAT: The timer is started with a one-second interval, and the callback method will be
        //  invoked on a thread pool thread. The callback method will then invoke StateHasChanged
        //  on the main UI thread.
        this._timer = new Timer(this.Timer_OnTick, null, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(1));
    }

    /// <summary>
    ///  Disposes the current timer instance and clears the timer reference.
    /// </summary>
    private void StopTimer()
    {
        this._timer?.Dispose();
        this._timer = null;
    }

    /// <summary>
    ///  Processes timer ticks by requesting a UI refresh when an active time entry is running and 
    ///  the component is not disposed.
    /// </summary>
    /// <remarks>
    ///  Skips processing when disposed or when no active start time exists. Uses InvokeAsync to
    ///  switch to the renderer context before calling StateHasChanged.</remarks>
    /// <param name="state">
    ///  An optional state object supplied by the timer callback.</param>
    private void Timer_OnTick(object? state)
    {
        // WHAT: Skip processing when the component is disposed or when no active start time exists.
        if (this._disposed || this.ActiveTimeEntry?.StartWork == null)
        {
            return;
        }

        // WHAT: Use InvokeAsync to switch to the renderer context before calling StateHasChanged.
        _ = this.InvokeAsync(() =>
        {
            if (!this._disposed)
            {
                this.StateHasChanged();
            }
        });
    }

    #endregion private
}