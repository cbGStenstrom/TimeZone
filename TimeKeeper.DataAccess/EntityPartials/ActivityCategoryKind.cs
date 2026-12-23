namespace TimeKeeper.DataAccess.Entities;
// Handwritten extension; not scaffolding output.
public class ActivityCategoryKind
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public ICollection<ActivityCategory> Categories { get; set; } = new List<ActivityCategory>();
}
