using System.Reflection;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Radzen;
using Radzen.Blazor;
using TimeKeeper.App.Api.Enums;
using TimeKeeper.App.Api.Services;
using TimeKeeper.App.Components.Dialogs;
using TimeKeeper.App.Components.WorkItemComponents;
using TimeKeeper.Domain.Models;
using TimeKeeper.Domain.Services.Interfaces;
using Xunit;

namespace TimeKeeper.App.Tests.Components.Categories;

public class ActivityCategoryTests
{
    [Fact]
    public void GridShowsCountsAndKeepsDeleteEnabled()
    {
        using var context = CreateContext();
        var rows = new List<ActivityCategory>
        {
            NewCategory(1, "Billable", types: 2, activities: 7),
            NewCategory(2, "Internal")
        };

        var grid = context.Render<ActivityCategoryGridComponent>(p => p.Add(c => c.Categories, rows));

        var cells = grid.FindAll("td").Select(td => td.TextContent.Trim()).ToList();
        Assert.Contains("Billable", cells);
        Assert.Contains("7", cells);
        var deletes = Buttons(grid, "btnDeleteCategory");
        Assert.False(deletes[0].Instance.Disabled);
        Assert.False(deletes[1].Instance.Disabled);
    }

    [Fact]
    public async Task SwitchingRowsWithoutChangesDoesNotPrompt()
    {
        using var context = CreateContext();
        var opened = false;
        context.Services.GetRequiredService<DialogService>().OnOpen += (_, _, _, _) => opened = true;
        var rows = new List<ActivityCategory> { NewCategory(1, "A"), NewCategory(2, "B") };
        var grid = context.Render<ActivityCategoryGridComponent>(p => p.Add(c => c.Categories, rows));

        await Click(grid, "btnEditCategory", 0);
        await Click(grid, "btnEditCategory", 0);

        Assert.False(opened);
        Assert.Single(Buttons(grid, "btnSaveCategory"));
    }

    [Fact]
    public async Task SwitchingRowsWithChangesPromptsAndDiscardRestoresName()
    {
        using var context = CreateContext();
        var dialogs = context.Services.GetRequiredService<DialogService>();
        dialogs.OnOpen += (_, _, _, _) => dialogs.Close(UnsavedChangesChoice.Discard);
        var rows = new List<ActivityCategory> { NewCategory(1, "A"), NewCategory(2, "B") };
        var grid = context.Render<ActivityCategoryGridComponent>(p => p.Add(c => c.Categories, rows));

        await Click(grid, "btnEditCategory", 0);
        rows[0].Name = "Changed";
        await Click(grid, "btnEditCategory", 0);

        Assert.Equal("A", rows[0].Name);
        Assert.Single(Buttons(grid, "btnSaveCategory"));
    }

    [Fact]
    public async Task CancelingThePromptKeepsTheEditedRow()
    {
        using var context = CreateContext();
        var dialogs = context.Services.GetRequiredService<DialogService>();
        dialogs.OnOpen += (_, _, _, _) => dialogs.Close(UnsavedChangesChoice.Cancel);
        var rows = new List<ActivityCategory> { NewCategory(1, "A"), NewCategory(2, "B") };
        var grid = context.Render<ActivityCategoryGridComponent>(p => p.Add(c => c.Categories, rows));

        await Click(grid, "btnEditCategory", 0);
        rows[0].Name = "Changed";
        await Click(grid, "btnEditCategory", 0);

        Assert.Equal("Changed", rows[0].Name);
        Assert.Single(Buttons(grid, "btnSaveCategory"));
    }

    [Fact]
    public async Task SavingTheRowShowsTheServiceErrorAndStaysInEditMode()
    {
        using var context = CreateContext();
        var rows = new List<ActivityCategory> { NewCategory(1, "A") };
        var grid = context.Render<ActivityCategoryGridComponent>(p => p
            .Add(c => c.Categories, rows)
            .Add(c => c.OnSave, _ => Task.FromResult<string?>(ActivityCategory.NameDuplicateMessage)));

        await Click(grid, "btnEditCategory", 0);
        await Click(grid, "btnSaveCategory", 0);

        Assert.Contains(ActivityCategory.NameDuplicateMessage, grid.Find("[role=alert]").TextContent);
        Assert.Single(Buttons(grid, "btnSaveCategory"));
    }

    [Fact]
    public async Task AddDialogSavesTheNameAndShowsValidationErrors()
    {
        var service = new CategoryServiceDouble();
        using var context = CreateContext(service);
        var dialog = context.Render<ActivityCategoryAddDialog>();

        service.Error = ActivityCategory.NameRequiredMessage;
        await Click(dialog, "btnAddCategory", 0);
        Assert.Contains(ActivityCategory.NameRequiredMessage, dialog.Find("[role=alert]").TextContent);

        service.Error = null;
        var box = dialog.FindComponents<RadzenTextBox>().First(b => b.Instance.Name == "txtCategoryName");
        await dialog.InvokeAsync(() => box.Instance.ValueChanged.InvokeAsync("Billable"));
        await Click(dialog, "btnAddCategory", 0);

        Assert.Equal("Billable", Assert.Single(service.Saved).Name);
    }

    [Fact]
    public void TypeGridShowsTheCategoryColumn()
    {
        using var context = CreateContext();
        var types = new List<WorkItemType>
        {
            new() { Id = 1, IsNew = false, Name = "Bug", IsEnabled = true, CategoryId = 5, CategoryName = "Billable" }
        };

        var grid = context.Render<WorkItemTypeGridComponent>(p => p
            .Add(c => c.WorkItemTypes, types)
            .Add(c => c.Categories, [NewCategory(5, "Billable")]));

        Assert.Contains("Category", grid.Markup);
        Assert.Contains("Billable", grid.FindAll("td").Select(td => td.TextContent.Trim()));
    }

    [Fact]
    public async Task DeletingAnInUseCategoryShowsAMessageAndDoesNotDelete()
    {
        var service = new CategoryServiceDouble();
        service.Rows.Add(NewCategory(1, "Billable", types: 1));
        using var context = CreateContext(service);
        var opened = false;
        var dialogs = context.Services.GetRequiredService<DialogService>();
        dialogs.OnOpen += (_, _, _, _) =>
        {
            opened = true;
            dialogs.Close(true);
        };
        var page = context.Render<TimeKeeper.App.Pages.TypeCategoryManagerPage>();

        await Click(page, "btnDeleteCategory", 0);

        Assert.True(opened);
        Assert.Empty(service.Deleted);
    }

    private static List<IRenderedComponent<RadzenButton>> Buttons(IRenderedComponent<TimeKeeper.App.Pages.TypeCategoryManagerPage> component, string name)
    {
        return [.. component.FindComponents<RadzenButton>().Where(b => b.Instance.Attributes?["Name"] as string == name)];
    }

    private static Task Click(IRenderedComponent<TimeKeeper.App.Pages.TypeCategoryManagerPage> component, string name, int index)
    {
        var button = Buttons(component, name)[index];
        return component.InvokeAsync(() => button.Instance.Click.InvokeAsync(new Microsoft.AspNetCore.Components.Web.MouseEventArgs()));
    }

    private static List<IRenderedComponent<RadzenButton>> Buttons(IRenderedComponent<ActivityCategoryGridComponent> component, string name)
    {
        return [.. component.FindComponents<RadzenButton>().Where(b => b.Instance.Attributes?["Name"] as string == name)];
    }

    private static List<IRenderedComponent<RadzenButton>> Buttons(IRenderedComponent<ActivityCategoryAddDialog> component, string name)
    {
        return [.. component.FindComponents<RadzenButton>().Where(b => b.Instance.Attributes?["Name"] as string == name)];
    }

    private static Task Click(IRenderedComponent<ActivityCategoryGridComponent> component, string name, int index)
    {
        var button = Buttons(component, name)[index];
        return component.InvokeAsync(() => button.Instance.Click.InvokeAsync(new Microsoft.AspNetCore.Components.Web.MouseEventArgs()));
    }

    private static Task Click(IRenderedComponent<ActivityCategoryAddDialog> component, string name, int index)
    {
        var button = Buttons(component, name)[index];
        return component.InvokeAsync(() => button.Instance.Click.InvokeAsync(new Microsoft.AspNetCore.Components.Web.MouseEventArgs()));
    }
    private static BunitContext CreateContext(CategoryServiceDouble? service = null)
    {
        var context = new BunitContext();
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        context.Services.AddSingleton<IActivityCategoryService>(service ?? new CategoryServiceDouble());
        context.Services.AddSingleton(DispatchProxy.Create<IProjectService, ThrowingProxy>());
        context.Services.AddSingleton(DispatchProxy.Create<ILaborerService, ThrowingProxy>());
        context.Services.AddSingleton(DispatchProxy.Create<ITimeEntryService, ThrowingProxy>());
        context.Services.AddSingleton(DispatchProxy.Create<IWorkItemService, ThrowingProxy>());
        context.Services.AddSingleton(new SessionService { User = new Laborer() });
        context.Services.AddScoped<DialogService>();
        context.Services.AddScoped<NotificationService>();
        return context;
    }

    private static ActivityCategory NewCategory(int id, string name, int types = 0, int activities = 0)
    {
        return new ActivityCategory { Id = id, IsNew = false, Name = name, ActivityTypeCount = types, ActivityCount = activities };
    }

    public class ThrowingProxy : DispatchProxy
    {
        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            throw new NotSupportedException(targetMethod?.Name);
        }
    }

    private sealed class CategoryServiceDouble : IActivityCategoryService
    {
        public string? Error { get; set; }

        public List<ActivityCategory> Saved { get; } = [];

        public List<int> Deleted { get; } = [];

        public List<ActivityCategory> Rows { get; } = [];

        public Task Delete(int id)
        {
            this.Deleted.Add(id);
            return Task.CompletedTask;
        }

        public Task<List<ActivityCategory>> GetCategories() => Task.FromResult(this.Rows);

        public Task Save(ActivityCategory model, Laborer user)
        {
            if (this.Error != null) throw new InvalidOperationException(this.Error);
            this.Saved.Add(model);
            return Task.CompletedTask;
        }
    }
}
