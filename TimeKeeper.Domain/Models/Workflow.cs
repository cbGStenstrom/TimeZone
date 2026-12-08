namespace TimeKeeper.Domain.Models;

/// <summary>
///  A named, ordered set of steps that can be assigned to an Activity Type.
/// </summary>
public class Workflow
{
    #region constants

    /// <summary>
    ///  The maximum number of steps a workflow may contain.
    /// </summary>
    public const int MaxSteps = 50;

    #endregion constants

    #region properties

    /// <summary>
    ///  Gets or sets the workflow identifier.
    /// </summary>
    public int Id { get; set; }

    /// <summary>
    ///  Gets or sets a value indicating whether the workflow has not been saved.
    /// </summary>
    public bool IsNew { get; set; } = true;

    /// <summary>
    ///  Gets or sets the workflow name, unique across workflows (case-insensitive).
    /// </summary>
    public string Name { get; set; } = "";

    /// <summary>
    ///  Gets or sets the optional description.
    /// </summary>
    public string? Description { get; set; }

    /// <summary>
    ///  Gets or sets a value indicating whether the workflow can be newly assigned to types.
    /// </summary>
    public bool IsEnabled { get; set; } = true;

    /// <summary>
    ///  Gets or sets the number of Activity Types using the workflow.
    /// </summary>
    public int ActivityTypeCount { get; set; }

    /// <summary>
    ///  Gets or sets the steps; the list order defines the sort order when saved.
    /// </summary>
    public List<WorkflowStep> Steps { get; set; } = [];

    /// <summary>
    ///  Gets the number of steps in the workflow.
    /// </summary>
    public int StepCount => this.Steps.Count;

    /// <summary>
    ///  Gets or sets the date the workflow was created.
    /// </summary>
    public DateTime CreatedDate { get; set; }

    /// <summary>
    ///  Gets or sets who created the workflow.
    /// </summary>
    public string CreatedBy { get; set; } = "";

    /// <summary>
    ///  Gets or sets the date the workflow was last updated.
    /// </summary>
    public DateTime UpdatedDate { get; set; }

    /// <summary>
    ///  Gets or sets who last updated the workflow.
    /// </summary>
    public string UpdatedBy { get; set; } = "";

    #endregion properties

    #region public

    /// <summary>
    ///  Validates the workflow and its steps.
    /// </summary>
    /// <remarks>
    ///  Trims names, then requires a name, a description within limits, between 1 and
    ///  <see cref="MaxSteps"/> steps, and unique step names (case-insensitive).</remarks>
    /// <exception cref="InvalidOperationException">
    ///  Thrown when any rule is violated.</exception>
    public void Validate()
    {
        this.Name = (this.Name ?? "").Trim();

        if (this.Name.Length == 0 || this.Name.Length > 120)
        {
            throw new InvalidOperationException("Name is required and must be at most 120 characters.");
        }

        if (this.Description?.Length > 1000)
        {
            throw new InvalidOperationException("Description must be at most 1000 characters.");
        }

        if (this.Steps.Count == 0)
        {
            throw new InvalidOperationException("A workflow requires at least one step.");
        }

        if (this.Steps.Count > MaxSteps)
        {
            throw new InvalidOperationException($"A workflow can have at most {MaxSteps} steps.");
        }

        foreach (var step in this.Steps)
        {
            step.Validate();
        }

        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        if (this.Steps.Any(step => !names.Add(step.Name)))
        {
            throw new InvalidOperationException("Step names must be unique within a workflow.");
        }
    }

    #endregion public
}
