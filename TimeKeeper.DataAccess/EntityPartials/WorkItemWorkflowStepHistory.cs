namespace TimeKeeper.DataAccess.Entities;
// Handwritten extension; not scaffolding output.
public class WorkItemWorkflowStepHistory
{
    public int Id { get; set; }
    public int WorkItemId { get; set; }
    public int? FromWorkflowStepId { get; set; }
    public int? ToWorkflowStepId { get; set; }
    public DateTime ChangedUtc { get; set; }
    public string ChangedBy { get; set; } = "";
    public int? TimeEntryId { get; set; }
}
