using TimeKeeper.Domain.Enums;

namespace TimeKeeper.Domain.Models;

/// <summary>
///  A named, ordered step within a <see cref="Workflow"/> that an activity can be placed in.
/// </summary>
public class WorkflowStep
{
    #region properties

    /// <summary>
    ///  Gets or sets the step identifier. Zero for a step that has not been saved.
    /// </summary>
    public int Id { get; set; }

    /// <summary>
    ///  Gets or sets the step name, unique within its workflow (case-insensitive).
    /// </summary>
    public string Name { get; set; } = "";

    /// <summary>
    ///  Gets or sets the optional system-defined role for this step.
    /// </summary>
    public WorkflowStepRole? Role { get; set; }

    /// <summary>
    ///  Gets or sets the one-based position of the step within its workflow.
    /// </summary>
    public int SortOrder { get; set; }

    /// <summary>
    ///  Gets or sets the date the step was created.
    /// </summary>
    public DateTime CreatedDate { get; set; }

    /// <summary>
    ///  Gets or sets who created the step.
    /// </summary>
    public string CreatedBy { get; set; } = "";

    /// <summary>
    ///  Gets or sets the date the step was last updated.
    /// </summary>
    public DateTime UpdatedDate { get; set; }

    /// <summary>
    ///  Gets or sets who last updated the step.
    /// </summary>
    public string UpdatedBy { get; set; } = "";

    #endregion properties

    #region public

    /// <summary>
    ///  Trims the name and verifies it is present and within the length limit.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    ///  Thrown when the name is blank or longer than 120 characters.</exception>
    public void Validate()
    {
        this.Name = (this.Name ?? "").Trim();

        if (this.Name.Length == 0 || this.Name.Length > 120)
        {
            throw new InvalidOperationException("Step name is required and must be at most 120 characters.");
        }

        if (this.Role.HasValue && !Enum.IsDefined(typeof(WorkflowStepRole), this.Role.Value))
        {
            throw new InvalidOperationException("Step role is not recognized.");
        }
    }

    #endregion public
}
