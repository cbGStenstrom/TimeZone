using TimeKeeper.App.Models;
using TimeKeeper.App.Services.Interfaces;
using TimeKeeper.Domain.Models;

namespace TimeKeeper.App.Services;

/// <summary>
///  Builds the activity actions popup items from the state of an activity.
/// </summary>
public class ActivityMenuItemProvider : IActivityMenuItemProvider
{
    #region constants

    /// <summary>
    ///  The activity type names that support the review actions.
    /// </summary>
    private static readonly string[] CodeTypeNames = ["bugfix", "feature", "chore", "techdebt"];

    #endregion constants

    #region IActivityMenuItemProvider Members

    /// <inheritdoc/>
    public IReadOnlyList<PopupMenuItem> GetItems(WorkItem workItem, int? runningWorkItemId)
    {
        bool isRunning = runningWorkItemId.HasValue && runningWorkItemId.Value == workItem.Id;
        bool isCode = ActivityMenuItemProvider.IsCodeActivity(workItem);
        bool isInReview = workItem.IsInReview || WorkflowRules.IsReviewStep(workItem.WorkflowStep);

        List<PopupMenuItem> items = [];

        items.Add(isRunning
            ? new PopupMenuItem { Key = ActivityMenuKeys.StopWork, Text = "Stop Work", Icon = "stop" }
            : new PopupMenuItem { Key = ActivityMenuKeys.StartActivity, Text = "Start Activity", Icon = "play_arrow" });

        items.Add(new PopupMenuItem { Key = ActivityMenuKeys.ViewNotes, Text = "View Notes", Icon = "notes" });

        items.Add(new PopupMenuItem {
            Key = ActivityMenuKeys.SubmitPr,
            Text = "Submit PR",
            Icon = "fact_check",
            IsVisible = isCode && isInReview
        });

        items.Add(new PopupMenuItem {
            Key = ActivityMenuKeys.Reactivate,
            Text = "Reactivate",
            Icon = "undo",
            IsVisible = isCode && isInReview
        });

        return items;
    }

    #endregion IActivityMenuItemProvider Members

    #region private

    /// <summary>
    ///  Determines whether the activity's type is one of the code types.
    /// </summary>
    /// <param name="workItem">
    ///  The activity to test.</param>
    /// <returns>
    ///  <see langword="true"/> for Bugfix, Feature, Chore and TechDebt activities.</returns>
    private static bool IsCodeActivity(WorkItem workItem)
    {
        string? typeName = workItem.Type?.Name?.Trim();
        return typeName != null && CodeTypeNames.Contains(typeName, StringComparer.OrdinalIgnoreCase);
    }

    #endregion private
}
