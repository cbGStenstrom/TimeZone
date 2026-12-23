namespace TimeKeeper.DataAccess.Entities;
// Handwritten extension; not scaffolding output.

/// <summary>
///  A system-defined workflow step role stored in dbo.WorkflowStepRoles.
/// </summary>
public class WorkflowStepRole
{
    /// <summary>
    ///  Gets or sets the role identifier matching the workflow step role enum.
    /// </summary>
    public int Id { get; set; }

    /// <summary>
    ///  Gets or sets the role label.
    /// </summary>
    public string Name { get; set; } = "";

    /// <summary>
    ///  Gets or sets the steps assigned to this role.
    /// </summary>
    public ICollection<WorkflowStep> Steps { get; set; } = new List<WorkflowStep>();
}
