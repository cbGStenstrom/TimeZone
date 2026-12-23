namespace TimeKeeper.App.Components.WorkItemComponents;

/// <summary>
///  Builds the confirmation text shown when the workflow of an Activity Type with existing
///  activities changes.
/// </summary>
public static class WorkflowChangeMessage
{
    #region public

    /// <summary>
    ///  Builds the confirmation message for a workflow change.
    /// </summary>
    /// <param name="activityCount">
    ///  The number of existing activities of the type.</param>
    /// <param name="newWorkflowName">
    ///  The name of the new workflow, or <see langword="null"/> when the workflow is removed.</param>
    /// <returns>
    ///  The confirmation message.</returns>
    public static string Build(int activityCount, string? newWorkflowName)
    {
        var activities = activityCount == 1 ? "1 existing Activity" : $"{activityCount:#,0} existing Activities";

        if (newWorkflowName == null)
        {
            return $"Removing the workflow will clear the workflow step of {activities} of this type. Continue?";
        }

        return $"Changing the workflow to '{newWorkflowName}' will automatically assign a step to {activities} of this type: "
            + "closed Activities go to the last step, Activities in review use an In Review role "
            + "(you will select one step for all of them when there are multiple; legacy name "
            + "matching remains when no role is assigned), and all others go to the first step. Continue?";
    }

    #endregion public
}
