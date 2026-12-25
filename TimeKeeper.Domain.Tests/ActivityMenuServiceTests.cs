using TimeKeeper.Domain.Enums;
using TimeKeeper.Domain.Models;
using TimeKeeper.Domain.Services;
using Xunit;
namespace TimeKeeper.Domain.Tests;

public class ActivityMenuServiceTests
{
    private const int Code = 1;
    private const int Meeting = 2;
    private const int TimeOff = 3;
    private const int Other = 4;

    private readonly ActivityMenuService menu = new(new ActivityCapabilityPolicy());

    private static WorkItem Activity(int? kindId, WorkflowStepRole? role = null, bool flag = false, string stepName = "Step")
    {
        return new WorkItem
        {
            Id = 1,
            IsInReview = flag,
            Type = new WorkItemType { CategoryId = 1, CategoryKindId = kindId },
            WorkflowStep = role == null ? null : new WorkflowStep { Id = 5, Name = stepName, Role = role }
        };
    }

    private string[] Keys(WorkItem item, bool running = false) =>
        this.menu.GetVisibleItems(new ActivityContext(item, running)).Select(i => i.Key).ToArray();

    [Theory]
    [InlineData(WorkflowStepRole.InReview, new[] { ActivityMenuKeys.Reactivate, ActivityMenuKeys.ReactivateAndBeginWork, ActivityMenuKeys.ViewNotes })]
    [InlineData(WorkflowStepRole.Queued, new[] { ActivityMenuKeys.BeginWork, ActivityMenuKeys.ViewNotes })]
    [InlineData(WorkflowStepRole.InProgress, new[] { ActivityMenuKeys.ResumeWork, ActivityMenuKeys.SubmitPr, ActivityMenuKeys.ViewNotes })]
    [InlineData(WorkflowStepRole.InTest, new[] { ActivityMenuKeys.ViewNotes })]
    [InlineData(WorkflowStepRole.Done, new[] { ActivityMenuKeys.ViewNotes })]
    [InlineData(WorkflowStepRole.Cancelled, new[] { ActivityMenuKeys.ViewNotes })]
    [InlineData(null, new[] { ActivityMenuKeys.ViewNotes })]
    public void CodeActivitiesShowTheItemsForTheirStepRole(WorkflowStepRole? role, string[] expected)
    {
        Assert.Equal(expected, this.Keys(Activity(Code, role)));
    }

    [Fact]
    public void MeetingsShowAttendAndViewNotesWhateverTheRole()
    {
        var expected = new[] { ActivityMenuKeys.Attend, ActivityMenuKeys.ViewNotes };

        Assert.Equal(expected, this.Keys(Activity(Meeting)));
        Assert.Equal(expected, this.Keys(Activity(Meeting, WorkflowStepRole.InReview)));
    }

    [Theory]
    [InlineData(Other)]
    [InlineData(null)]
    public void OtherAndUnclassifiedActivitiesShowOnlyViewNotes(int? kindId)
    {
        Assert.Equal(new[] { ActivityMenuKeys.ViewNotes }, this.Keys(Activity(kindId, WorkflowStepRole.InProgress)));
        Assert.Equal(new[] { ActivityMenuKeys.ViewNotes }, this.Keys(Activity(kindId, WorkflowStepRole.InProgress), running: true));
    }

    [Fact]
    public void RunningCodeActivitiesShowEndWorkAndSubmitPrAndEndWorkWhateverTheRole()
    {
        var expected = new[] { ActivityMenuKeys.EndWork, ActivityMenuKeys.SubmitPrAndEndWork, ActivityMenuKeys.ViewNotes };

        Assert.Equal(expected, this.Keys(Activity(Code, WorkflowStepRole.InProgress), running: true));
        Assert.Equal(expected, this.Keys(Activity(Code, WorkflowStepRole.Queued), running: true));
        Assert.Equal(expected, this.Keys(Activity(Code, role: null), running: true));
    }

    [Fact]
    public void MeetingsShowLeaveWhileRunning()
    {
        Assert.Equal(new[] { ActivityMenuKeys.Leave, ActivityMenuKeys.ViewNotes }, this.Keys(Activity(Meeting), running: true));
    }

    [Fact]
    public void TimeOffShowsTakeNowWhenIdleAndEndWorkWhenRunning()
    {
        Assert.Equal(new[] { ActivityMenuKeys.TakeNow, ActivityMenuKeys.ViewNotes }, this.Keys(Activity(TimeOff)));
        Assert.Equal(new[] { ActivityMenuKeys.EndWork, ActivityMenuKeys.ViewNotes }, this.Keys(Activity(TimeOff), running: true));
    }
    [Fact]
    public void TheLegacyFlagAndStepNamesAreNeverConsulted()
    {
        var flagWithoutWorkflow = this.Keys(Activity(Code, role: null, flag: true));
        var staleFlagInProgress = this.Keys(Activity(Code, WorkflowStepRole.InProgress, flag: true));
        var namedReviewNoRole = new WorkItem
        {
            Type = new WorkItemType { CategoryKindId = Code },
            WorkflowStep = new WorkflowStep { Name = "In Review", Role = null }
        };

        Assert.Equal(new[] { ActivityMenuKeys.ViewNotes }, flagWithoutWorkflow);
        Assert.DoesNotContain(ActivityMenuKeys.Reactivate, staleFlagInProgress);
        Assert.Equal(new[] { ActivityMenuKeys.ViewNotes }, this.Keys(namedReviewNoRole));
    }

    [Fact]
    public void IsAllowedRejectsHiddenAndUnknownActions()
    {
        var context = new ActivityContext(Activity(Meeting), IsRunning: false);

        Assert.True(this.menu.IsAllowed(ActivityMenuKeys.Attend, context));
        Assert.False(this.menu.IsAllowed(ActivityMenuKeys.Leave, context));
        Assert.False(this.menu.IsAllowed(ActivityMenuKeys.SubmitPr, context));
        Assert.False(this.menu.IsAllowed("Nope", context));
    }
}
