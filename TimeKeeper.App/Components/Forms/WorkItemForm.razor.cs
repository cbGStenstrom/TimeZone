using Microsoft.AspNetCore.Components;
using Microsoft.EntityFrameworkCore.Infrastructure;
using TimeKeeper.Domain.Models;
using TimeKeeper.Domain.Services;
using TimeKeeper.Domain.Services.Interfaces;

namespace TimeKeeper.App.Components.Forms
{
    public partial class WorkItemForm : ComponentBase
    {
        #region injected services

        [Inject]
        public IProjectService? ProjectSvc { get; set; }

        #endregion injected services

        #region parameters

        [Parameter]
        public WorkItem? WorkItem { get; set; }

        [Parameter]
        public EventCallback WorkItemChanged { get; set; }

        #endregion parameters

        #region properties

        List<Project> ProjectList { get; set; } = new List<Project>();

        bool ShowValidation { get; set; } = false;

        [Inject] public IWorkItemTypeService TypeSvc { get; set; } = default!;

        [Inject] public IWorkflowService WorkflowSvc { get; set; } = default!;

        List<WorkItemType> AllTypes { get; set; } = [];
        List<WorkItemType> WorkItemTypes { get; set; } = [];
        List<Workflow> Workflows { get; set; } = [];
        bool RetainsDisabledType => WorkItem?.IsNew == false && WorkItem.Type?.IsEnabled == false && WorkItem.WorkItemType == WorkItem.Type.Id;

        /// <summary>
        ///  Gets the workflow of the selected Activity Type, or <see langword="null"/> when the type
        ///  has none.
        /// </summary>
        Workflow? SelectedWorkflow
        {
            get
            {
                var workflowId = this.AllTypes.FirstOrDefault(t => t.Id == this.WorkItem?.WorkItemType)?.WorkflowId;
                return workflowId == null ? null : this.Workflows.FirstOrDefault(w => w.Id == workflowId);
            }
        }

        #endregion properties

        #region events

        [Parameter]
        public EventCallback<WorkItem> OnWorkItemChanged { get; set; }

        #endregion events

        #region data

        async Task PopulateProjectList()
        {
            List<Project> data = (this.ProjectSvc != null) ? await this.ProjectSvc.GetProjects() : new List<Project>();
            this.ProjectList = data;
        }

        #endregion data

        #region lifecycle

        protected async override Task OnInitializedAsync()
        {
            await this.PopulateProjectList();
        }

        protected override async Task OnParametersSetAsync()
        {
            await RefreshWorkItemTypes();
        }

        private async Task RefreshWorkItemTypes()
        {
            // Reused forms and open dropdowns must reflect current type management changes.
            var allTypes = await TypeSvc.GetTypes();
            AllTypes = allTypes;
            Workflows = await WorkflowSvc.GetWorkflows();
            WorkItemTypes = allTypes.Where(t => t.IsEnabled).ToList();
            if (WorkItem?.IsNew == false)
                WorkItem.Type = allTypes.SingleOrDefault(t => t.Id == WorkItem.WorkItemType);

            // A new activity defaults to the first step of its type's workflow.
            if (WorkItem?.IsNew == true && WorkItem.WorkflowStepId == null)
                WorkItem.WorkflowStepId = FirstStepId();
        }

        /// <summary>
        ///  Gets the first step of the selected workflow.
        /// </summary>
        /// <returns>
        ///  The first step identifier, or <see langword="null"/> when there is no workflow.</returns>
        int? FirstStepId() => SelectedWorkflow?.Steps.OrderBy(s => s.SortOrder).FirstOrDefault()?.Id;

        #endregion lifecycle

        #region event handlers

        public async Task Form_OnChange()
        {
            if (OnWorkItemChanged.HasDelegate)
            {
                await this.OnWorkItemChanged.InvokeAsync();
            }
        }

        /// <summary>
        ///  Applies a newly selected Activity Type and resets the workflow step.
        /// </summary>
        /// <remarks>
        ///  A new activity defaults to the first step of the new workflow; an existing activity
        ///  must be prompted to choose a step, so its step is cleared. A type without a workflow
        ///  always clears the step.</remarks>
        /// <param name="typeId">
        ///  The selected type identifier.</param>
        /// <returns>
        ///  A task that represents the asynchronous operation.</returns>
        async Task ddlWorkItemType_OnValueChanged(int? typeId)
        {
            if (WorkItem == null) return;

            var changed = WorkItem.WorkItemType != typeId;
            WorkItem.WorkItemType = typeId;
            if (changed)
            {
                WorkItem.WorkflowStepId = WorkItem.IsNew ? FirstStepId() : null;
            }

            await Form_OnChange();
        }

        /// <summary>
        ///  Applies the step selected by the user; any step of the workflow may be chosen.
        /// </summary>
        /// <param name="stepId">
        ///  The selected step identifier.</param>
        /// <returns>
        ///  A task that represents the asynchronous operation.</returns>
        async Task ddlWorkflowStep_OnValueChanged(int? stepId)
        {
            if (WorkItem == null) return;

            WorkItem.WorkflowStepId = stepId;
            await Form_OnChange();
        }

        #endregion event handlers

        #region private
        #endregion private

        #region public

        public void Rollback()
        {
            this.WorkItem?.RevertToSnapshot();
        }

        public bool Validate()
        {
            bool isValid = true;

            if (WorkItem?.ProjectId == null)
            {
                isValid = false;
            }

            if (WorkItem?.WorkItemType == null)
            {
                isValid = false;
            }

            if (string.IsNullOrWhiteSpace(WorkItem?.ActivityNumber))
            {
                isValid = false;
            }

            if (string.IsNullOrWhiteSpace(WorkItem?.Title))
            {
                isValid = false;
            }

            if (SelectedWorkflow != null && WorkItem?.WorkflowStepId == null)
            {
                isValid = false;
            }

            this.ShowValidation = !isValid;

            StateHasChanged();

            return isValid;
        }

        #endregion public
    }
}
