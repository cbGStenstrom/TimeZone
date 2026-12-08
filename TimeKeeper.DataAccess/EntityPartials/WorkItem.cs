namespace TimeKeeper.DataAccess.Entities;

public partial class WorkItem
{
    public virtual WorkItemType Type { get; set; } = null!;
    public int? WorkflowStepId { get; set; }
    public virtual WorkflowStep? WorkflowStep { get; set; }
}
