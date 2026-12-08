using Microsoft.AspNetCore.Components;
using TimeKeeper.Domain.Models;

namespace TimeKeeper.App.Components.Forms;

public partial class WorkItemTypeFields : ComponentBase
{
    #region parameters

    /// <summary>
    ///  Gets or sets the Activity Type being edited.
    /// </summary>
    [Parameter, EditorRequired]
    public WorkItemType Model { get; set; } = default!;

    /// <summary>
    ///  Gets or sets the enabled workflows that can be selected.
    /// </summary>
    [Parameter]
    public IEnumerable<Workflow> Workflows { get; set; } = [];

    #endregion parameters

    #region properties

    /// <summary>
    ///  Gets the workflows offered in the dropdown, including the type's current workflow when it
    ///  is disabled so the selection is not silently lost.
    /// </summary>
    private List<Workflow> WorkflowChoices => WorkflowChoiceBuilder.Build(this.Workflows, this.Model);

    #endregion properties
}
