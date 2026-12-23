using Microsoft.EntityFrameworkCore;
namespace TimeKeeper.DataAccess.Entities;

public partial class TimeKeeperDbContext
{
    public virtual DbSet<WorkItemType> WorkItemTypes { get; set; } = null!;
    public virtual DbSet<ActivityCategory> ActivityCategories { get; set; } = null!;
    public virtual DbSet<ActivityCategoryKind> ActivityCategoryKinds { get; set; } = null!;
    public virtual DbSet<Workflow> Workflows { get; set; } = null!;
    public virtual DbSet<WorkflowStep> WorkflowSteps { get; set; } = null!;

    /// <summary>
    ///  Gets or sets the system-defined workflow step roles.
    /// </summary>
    public virtual DbSet<WorkflowStepRole> WorkflowStepRoles { get; set; } = null!;
    public virtual DbSet<WorkItemWorkflowStepHistory> WorkItemWorkflowStepHistory { get; set; } = null!;
    partial void OnModelCreatingPartial(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<WorkItemType>(e =>
        {
            e.ToTable("WorkItemTypes", t => t.HasCheckConstraint("CK_WorkItemTypes_Name", "LEN(LTRIM(RTRIM(Name))) > 0"));
            e.HasKey(t => t.Id);
            e.Property(t => t.Id).UseIdentityColumn();
            e.Property(t => t.Name).IsRequired().HasMaxLength(120).UseCollation("Latin1_General_100_CI_AS");
            e.HasIndex(t => t.Name).IsUnique().HasDatabaseName("UQ_WorkItemTypes_Name");
            e.Property(t => t.Description).HasMaxLength(1000);
            e.Property(t => t.Icon).HasMaxLength(120);
            e.Property(t => t.CreatedBy).IsRequired().HasMaxLength(120).HasDefaultValue("AUTO");
            e.Property(t => t.UpdatedBy).IsRequired().HasMaxLength(120).HasDefaultValue("AUTO");
            e.Property(t => t.CreatedDate).HasColumnType("datetime").HasDefaultValueSql("getutcdate()");
            e.Property(t => t.UpdatedDate).HasColumnType("datetime").HasDefaultValueSql("getutcdate()");
        });
        modelBuilder.Entity<ActivityCategory>(e =>
        {
            e.ToTable("ActivityCategories", t => t.HasCheckConstraint("CK_ActivityCategories_Name", "LEN(LTRIM(RTRIM(Name))) > 0"));
            e.HasKey(c => c.Id);
            e.Property(c => c.Id).UseIdentityColumn();
            e.Property(c => c.Name).IsRequired().HasMaxLength(120).UseCollation("Latin1_General_100_CI_AS");
            e.HasIndex(c => c.Name).IsUnique().HasDatabaseName("UQ_ActivityCategories_Name");
            e.Property(c => c.CreatedBy).IsRequired().HasMaxLength(120).HasDefaultValue("AUTO");
            e.Property(c => c.UpdatedBy).IsRequired().HasMaxLength(120).HasDefaultValue("AUTO");
            e.Property(c => c.CreatedDate).HasColumnType("datetime").HasDefaultValueSql("getutcdate()");
            e.Property(c => c.UpdatedDate).HasColumnType("datetime").HasDefaultValueSql("getutcdate()");
        });
        modelBuilder.Entity<ActivityCategoryKind>(e =>
        {
            e.ToTable("ActivityCategoryKinds", t => t.HasCheckConstraint("CK_ActivityCategoryKinds_Name", "LEN(LTRIM(RTRIM(Name))) > 0"));
            e.HasKey(k => k.Id);
            e.Property(k => k.Id).ValueGeneratedNever();
            e.Property(k => k.Name).IsRequired().HasMaxLength(60).UseCollation("Latin1_General_100_CI_AS");
            e.HasIndex(k => k.Name).IsUnique().HasDatabaseName("UQ_ActivityCategoryKinds_Name");
            e.HasData(
                new ActivityCategoryKind { Id = 1, Name = "Code" },
                new ActivityCategoryKind { Id = 2, Name = "Meeting" },
                new ActivityCategoryKind { Id = 3, Name = "TimeOff" },
                new ActivityCategoryKind { Id = 4, Name = "Other" });
        });
        modelBuilder.Entity<ActivityCategory>().HasOne(c => c.Kind).WithMany(k => k.Categories)
         .HasForeignKey(c => c.CategoryKindId).HasConstraintName("FK_ActivityCategories_ActivityCategoryKinds").OnDelete(DeleteBehavior.NoAction);
        modelBuilder.Entity<ActivityCategory>().HasIndex(c => c.CategoryKindId).HasDatabaseName("IX_ActivityCategories_CategoryKindId");
        modelBuilder.Entity<WorkItemType>().HasOne(t => t.Category).WithMany(c => c.WorkItemTypes)
         .HasForeignKey(t => t.CategoryId).HasConstraintName("FK_WorkItemTypes_ActivityCategories").OnDelete(DeleteBehavior.NoAction);
        modelBuilder.Entity<WorkItemType>().HasIndex(t => t.CategoryId).HasDatabaseName("IX_WorkItemTypes_CategoryId");
        modelBuilder.Entity<WorkItem>().Property(w => w.WorkItemType).HasDefaultValue((object?)null).ValueGeneratedNever();
        modelBuilder.Entity<WorkItem>().HasOne(w => w.Type).WithMany(t => t.WorkItems)
         .HasForeignKey(w => w.WorkItemType).IsRequired().OnDelete(DeleteBehavior.NoAction);
        modelBuilder.Entity<WorkItem>().HasIndex(w => w.WorkItemType);
        modelBuilder.Entity<Workflow>(e =>
        {
            e.ToTable("Workflows", t => t.HasCheckConstraint("CK_Workflows_Name", "LEN(LTRIM(RTRIM(Name))) > 0"));
            e.HasKey(w => w.Id);
            e.Property(w => w.Id).UseIdentityColumn();
            e.Property(w => w.Name).IsRequired().HasMaxLength(120).UseCollation("Latin1_General_100_CI_AS");
            e.HasIndex(w => w.Name).IsUnique().HasDatabaseName("UQ_Workflows_Name");
            e.Property(w => w.Description).HasMaxLength(1000);
            e.Property(w => w.CreatedBy).IsRequired().HasMaxLength(120).HasDefaultValue("AUTO");
            e.Property(w => w.UpdatedBy).IsRequired().HasMaxLength(120).HasDefaultValue("AUTO");
            e.Property(w => w.CreatedDate).HasColumnType("datetime").HasDefaultValueSql("getutcdate()");
            e.Property(w => w.UpdatedDate).HasColumnType("datetime").HasDefaultValueSql("getutcdate()");
        });
        modelBuilder.Entity<WorkflowStepRole>(e =>
        {
            e.ToTable("WorkflowStepRoles", t => t.HasCheckConstraint("CK_WorkflowStepRoles_Name", "LEN(LTRIM(RTRIM(Name))) > 0"));
            e.HasKey(r => r.Id);
            e.Property(r => r.Id).ValueGeneratedNever();
            e.Property(r => r.Name).IsRequired().HasMaxLength(60).UseCollation("Latin1_General_100_CI_AS");
            e.HasIndex(r => r.Name).IsUnique().HasDatabaseName("UQ_WorkflowStepRoles_Name");
            e.HasData(
                new WorkflowStepRole { Id = 1, Name = "Queued" },
                new WorkflowStepRole { Id = 2, Name = "In Progress" },
                new WorkflowStepRole { Id = 3, Name = "In Review" },
                new WorkflowStepRole { Id = 4, Name = "In Test" },
                new WorkflowStepRole { Id = 5, Name = "Done" },
                new WorkflowStepRole { Id = 6, Name = "Cancelled" });
        });
        modelBuilder.Entity<WorkflowStep>(e =>
        {
            e.ToTable("WorkflowSteps", t => t.HasCheckConstraint("CK_WorkflowSteps_Name", "LEN(LTRIM(RTRIM(Name))) > 0"));
            e.HasKey(s => s.Id);
            e.Property(s => s.Id).UseIdentityColumn();
            e.Property(s => s.Name).IsRequired().HasMaxLength(120).UseCollation("Latin1_General_100_CI_AS");
            e.HasIndex(s => new { s.WorkflowId, s.Name }).IsUnique().HasDatabaseName("UQ_WorkflowSteps_Workflow_Name");
            e.HasIndex(s => new { s.WorkflowId, s.SortOrder }).IsUnique().HasDatabaseName("UQ_WorkflowSteps_Workflow_SortOrder");
            e.HasIndex(s => s.WorkflowStepRoleId).HasDatabaseName("IX_WorkflowSteps_WorkflowStepRoleId");
            e.Property(s => s.CreatedBy).IsRequired().HasMaxLength(120).HasDefaultValue("AUTO");
            e.Property(s => s.UpdatedBy).IsRequired().HasMaxLength(120).HasDefaultValue("AUTO");
            e.Property(s => s.CreatedDate).HasColumnType("datetime").HasDefaultValueSql("getutcdate()");
            e.Property(s => s.UpdatedDate).HasColumnType("datetime").HasDefaultValueSql("getutcdate()");
            e.HasOne(s => s.Workflow).WithMany(w => w.Steps).HasForeignKey(s => s.WorkflowId)
             .HasConstraintName("FK_WorkflowSteps_Workflows").OnDelete(DeleteBehavior.Cascade);
            e.HasOne(s => s.Role).WithMany(r => r.Steps).HasForeignKey(s => s.WorkflowStepRoleId)
             .HasConstraintName("FK_WorkflowSteps_WorkflowStepRoles").OnDelete(DeleteBehavior.NoAction);
        });
        modelBuilder.Entity<WorkItemType>().HasOne(t => t.Workflow).WithMany(w => w.WorkItemTypes)
         .HasForeignKey(t => t.WorkflowId).HasConstraintName("FK_WorkItemTypes_Workflows").OnDelete(DeleteBehavior.NoAction);
        modelBuilder.Entity<WorkItemType>().HasIndex(t => t.WorkflowId).HasDatabaseName("IX_WorkItemTypes_WorkflowId");
        modelBuilder.Entity<WorkItem>().HasOne(w => w.WorkflowStep).WithMany(s => s.WorkItems)
         .HasForeignKey(w => w.WorkflowStepId).HasConstraintName("FK_WorkItems_WorkflowSteps").OnDelete(DeleteBehavior.NoAction);
        modelBuilder.Entity<WorkItem>().HasIndex(w => w.WorkflowStepId).HasDatabaseName("IX_WorkItems_WorkflowStepId");
        modelBuilder.Entity<WorkItemWorkflowStepHistory>(e =>
        {
            e.ToTable("WorkItemWorkflowStepHistory");
            e.HasKey(h => h.Id);
            e.Property(h => h.Id).UseIdentityColumn();
            e.Property(h => h.ChangedBy).IsRequired().HasMaxLength(120).HasDefaultValue("AUTO");
            e.Property(h => h.ChangedUtc).HasColumnType("datetime").HasDefaultValueSql("getutcdate()");
            e.HasIndex(h => new { h.WorkItemId, h.ChangedUtc }).HasDatabaseName("IX_WorkItemWorkflowStepHistory_WorkItemId");
            e.HasIndex(h => h.TimeEntryId).HasDatabaseName("IX_WorkItemWorkflowStepHistory_TimeEntryId");
            e.HasOne<WorkItem>().WithMany().HasForeignKey(h => h.WorkItemId)
             .HasConstraintName("FK_WorkItemWorkflowStepHistory_WorkItems").OnDelete(DeleteBehavior.Cascade);
            e.HasOne<WorkflowStep>().WithMany().HasForeignKey(h => h.FromWorkflowStepId)
             .HasConstraintName("FK_WorkItemWorkflowStepHistory_FromStep").OnDelete(DeleteBehavior.NoAction);
            e.HasOne<WorkflowStep>().WithMany().HasForeignKey(h => h.ToWorkflowStepId)
             .HasConstraintName("FK_WorkItemWorkflowStepHistory_ToStep").OnDelete(DeleteBehavior.NoAction);
        });
    }
}
