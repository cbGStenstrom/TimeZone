namespace TimeKeeper.DataAccess.Entities;
// Handwritten extension; not scaffolding output.
public class WorkflowStep
{
    public int Id { get; set; }
    public int WorkflowId { get; set; }
    public string Name { get; set; } = "";
    public int SortOrder { get; set; }
    public DateTime CreatedDate { get; set; }
    public string CreatedBy { get; set; } = "";
    public DateTime UpdatedDate { get; set; }
    public string UpdatedBy { get; set; } = "";
    public Workflow Workflow { get; set; } = null!;
    public ICollection<WorkItem> WorkItems { get; set; } = new List<WorkItem>();
}
