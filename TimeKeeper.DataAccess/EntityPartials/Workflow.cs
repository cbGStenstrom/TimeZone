namespace TimeKeeper.DataAccess.Entities;
// Handwritten extension; not scaffolding output.
public class Workflow
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public bool IsEnabled { get; set; }
    public DateTime CreatedDate { get; set; }
    public string CreatedBy { get; set; } = "";
    public DateTime UpdatedDate { get; set; }
    public string UpdatedBy { get; set; } = "";
    public ICollection<WorkflowStep> Steps { get; set; } = new List<WorkflowStep>();
    public ICollection<WorkItemType> WorkItemTypes { get; set; } = new List<WorkItemType>();
}
