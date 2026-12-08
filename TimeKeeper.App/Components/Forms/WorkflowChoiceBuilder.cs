using TimeKeeper.Domain.Models;

namespace TimeKeeper.App.Components.Forms;

/// <summary>
///  Builds the workflow choices shown for an Activity Type.
/// </summary>
public static class WorkflowChoiceBuilder
{
    #region public

    /// <summary>
    ///  Builds the list of selectable workflows for a type.
    /// </summary>
    /// <remarks>
    ///  When the type's current workflow is not among the enabled workflows (it was disabled), a
    ///  placeholder entry is appended so the current value stays visible.</remarks>
    /// <param name="enabledWorkflows">
    ///  The enabled workflows.</param>
    /// <param name="type">
    ///  The Activity Type being edited.</param>
    /// <returns>
    ///  The workflows to offer.</returns>
    public static List<Workflow> Build(IEnumerable<Workflow> enabledWorkflows, WorkItemType type)
    {
        var choices = enabledWorkflows.ToList();
        if (type.WorkflowId != null && choices.All(w => w.Id != type.WorkflowId))
        {
            choices.Add(new Workflow { Id = type.WorkflowId.Value, Name = $"{type.WorkflowName} (Disabled)" });
        }

        return choices;
    }

    #endregion public
}
