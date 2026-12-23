using TimeKeeper.Domain.Models;
using TimeKeeper.Domain.Services;
using Xunit;
namespace TimeKeeper.Domain.Tests;

public class ActivityCapabilityPolicyTests
{
    private readonly ActivityCapabilityPolicy policy = new();

    [Theory]
    [InlineData(1, true)]
    [InlineData(2, false)]
    [InlineData(3, false)]
    [InlineData(4, false)]
    [InlineData(99, false)]
    [InlineData(null, false)]
    public void SoftwareLifecycleIsSupportedOnlyForCodeKind(int? kindId, bool expected)
    {
        var activity = new WorkItem { Type = new WorkItemType { CategoryId = 7, CategoryKindId = kindId } };

        Assert.Equal(expected, this.policy.SupportsSoftwareLifecycle(activity));
    }

    [Fact]
    public void SoftwareLifecycleFailsClosedWithoutTypeCategoryOrActivity()
    {
        Assert.False(this.policy.SupportsSoftwareLifecycle(null));
        Assert.False(this.policy.SupportsSoftwareLifecycle(new WorkItem()));
        Assert.False(this.policy.SupportsSoftwareLifecycle(new WorkItem { Type = new WorkItemType { Name = "Code" } }));
    }
}
