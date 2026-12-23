using TimeKeeper.Domain.Models;

namespace TimeKeeper.App.Components.WorkItemComponents;

/// <summary>
///  Carries an edited work item type and its optional bulk In Review destination.
/// </summary>
/// <param name="Model">
///  The edited work item type.</param>
/// <param name="InReviewStepId">
///  The destination applied to all existing review activities when selected.</param>
public record WorkItemTypeUpdateRequest(WorkItemType Model, int? InReviewStepId);
