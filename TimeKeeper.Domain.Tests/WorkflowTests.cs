using TimeKeeper.Domain.Enums;
using TimeKeeper.Domain.Models;
using Xunit;
namespace TimeKeeper.Domain.Tests;

public class WorkflowTests
{
    private static Workflow Valid(params string[] steps) => new()
    {
        Name = " Delivery ",
        Steps = steps.Select(s => new WorkflowStep { Name = s }).ToList()
    };

    private static List<WorkflowStep> Steps(params string[] names) =>
        names.Select((n, i) => new WorkflowStep { Id = 100 + i, Name = n, SortOrder = i + 1 }).ToList();

    [Fact]
    public void ValidateTrimsNamesAndAcceptsOneToFiftySteps()
    {
        var one = Valid("  New ");
        one.Validate();
        Assert.Equal("Delivery", one.Name);
        Assert.Equal("New", one.Steps[0].Name);

        var fifty = Valid(Enumerable.Range(1, Workflow.MaxSteps).Select(i => "S" + i).ToArray());
        fifty.Validate();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void ValidateRejectsBlankWorkflowName(string name)
    {
        var workflow = Valid("New");
        workflow.Name = name;
        Assert.Throws<InvalidOperationException>(workflow.Validate);
    }

    [Fact]
    public void ValidateRejectsNoStepsTooManyStepsBlankAndDuplicateSteps()
    {
        Assert.Throws<InvalidOperationException>(Valid().Validate);
        Assert.Throws<InvalidOperationException>(Valid(Enumerable.Range(1, Workflow.MaxSteps + 1).Select(i => "S" + i).ToArray()).Validate);
        Assert.Throws<InvalidOperationException>(Valid("New", "  ").Validate);
        Assert.Throws<InvalidOperationException>(Valid("Review", " review ").Validate);
    }

    [Fact]
    public void ResolveStepDefaultsToFirstAndRequiresMembership()
    {
        var steps = Steps("New", "Done");
        Assert.Equal(100, WorkflowRules.ResolveStep(steps, null));
        Assert.Equal(101, WorkflowRules.ResolveStep(steps, 101));
        Assert.Throws<InvalidOperationException>(() => WorkflowRules.ResolveStep(steps, 999));
    }

    [Fact]
    public void ResolveStepWithoutWorkflowRequiresNull()
    {
        Assert.Null(WorkflowRules.ResolveStep(null, null));
        Assert.Throws<InvalidOperationException>(() => WorkflowRules.ResolveStep(null, 100));
    }

    [Theory]
    [InlineData(true, false, 100)]
    [InlineData(false, false, 102)]
    [InlineData(false, true, 102)]
    [InlineData(true, true, 101)]
    public void MapLegacyStatusFollowsOpenAndReviewRules(bool isOpen, bool isInReview, int expected)
    {
        var steps = Steps("To Do", "Under REVIEW", "Done");
        Assert.Equal(expected, WorkflowRules.MapLegacyStatus(steps, isOpen, isInReview)?.Id);
    }

    [Fact]
    public void MapLegacyStatusFallsBackToFirstStepWithoutReviewStepAndNullWithoutSteps()
    {
        Assert.Equal(100, WorkflowRules.MapLegacyStatus(Steps("A", "B"), true, true)?.Id);
        Assert.Null(WorkflowRules.MapLegacyStatus([], true, false));
    }

    [Theory]
    [InlineData(WorkflowStepRole.InReview, true)]
    [InlineData(WorkflowStepRole.InProgress, false)]
    [InlineData(null, false)]
    public void ResolveIsInReviewUsesTheStepRoleNotItsName(WorkflowStepRole? role, bool expected)
    {
        var step = new WorkflowStep { Name = "In Review", Role = role };
        Assert.Equal(expected, WorkflowRules.ResolveIsInReview(step, !expected));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ResolveIsInReviewKeepsCurrentValueWithoutStep(bool current)
    {
        Assert.Equal(current, WorkflowRules.ResolveIsInReview(null, current));
    }

    [Fact]
    public void FindStepsByRoleReturnsEveryStepWithTheRole()
    {
        var steps = Steps("A", "B", "C");
        steps[0].Role = WorkflowStepRole.InProgress;
        steps[2].Role = WorkflowStepRole.InProgress;

        Assert.Equal([100, 102], WorkflowRules.FindStepsByRole(steps, WorkflowStepRole.InProgress).Select(s => s.Id));
        Assert.Empty(WorkflowRules.FindStepsByRole(steps, WorkflowStepRole.Done));
        Assert.Empty(WorkflowRules.FindStepsByRole(null, WorkflowStepRole.Done));
    }
    [Fact]
    public void MapLegacyStatusPrefersInReviewRoleBeforeTheLegacyNameFallback()
    {
        var steps = Steps("Review", "Quality Check", "Done");
        steps[0].Role = WorkflowStepRole.Queued;
        steps[1].Role = WorkflowStepRole.InReview;

        Assert.Equal(101, WorkflowRules.MapLegacyStatus(steps, true, true)?.Id);
    }

    [Fact]
    public void MapLegacyStatusRequiresASelectionWhenTheReviewRoleIsNotUnique()
    {
        var steps = Steps("Peer Check", "Review", "Done");
        steps[0].Role = WorkflowStepRole.InReview;
        steps[1].Role = WorkflowStepRole.InReview;
        steps[2].Role = WorkflowStepRole.InReview;

        Assert.Throws<InvalidOperationException>(() => WorkflowRules.MapLegacyStatus(steps, true, true));
        Assert.Equal(102, WorkflowRules.MapLegacyStatus(steps, true, true, 102)?.Id);
        Assert.Throws<InvalidOperationException>(() => WorkflowRules.MapLegacyStatus(steps, true, true, 999));
    }

    [Fact]
    public void WorkItemDirtyAndRevertTrackWorkflowStep()
    {
        var item = new WorkItem { Id = 5, Title = "T", WorkflowStepId = 1 };
        item.TakeSnapshot();
        Assert.False(item.IsDirty());
        item.WorkflowStepId = 2;
        Assert.True(item.IsDirty());
        item.RevertToSnapshot();
        Assert.Equal(1, item.WorkflowStepId);
    }
}
