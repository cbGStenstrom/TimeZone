CREATE TABLE dbo.WorkItemWorkflowStepHistory
(
 Id INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_WorkItemWorkflowStepHistory PRIMARY KEY,
 WorkItemId INT NOT NULL,
 FromWorkflowStepId INT NULL,
 ToWorkflowStepId INT NULL,
 ChangedUtc DATETIME NOT NULL DEFAULT GETUTCDATE(),
 ChangedBy NVARCHAR(120) NOT NULL DEFAULT 'AUTO',
 -- Soft link to the time entry entered with the change. No foreign key: TimeEntries cascades from
 -- WorkItems, so a second path from this table would be rejected; the link may outlive the entry.
 TimeEntryId INT NULL,
 CONSTRAINT FK_WorkItemWorkflowStepHistory_WorkItems FOREIGN KEY (WorkItemId) REFERENCES dbo.WorkItems(ID) ON DELETE CASCADE,
 CONSTRAINT FK_WorkItemWorkflowStepHistory_FromStep FOREIGN KEY (FromWorkflowStepId) REFERENCES dbo.WorkflowSteps(Id),
 CONSTRAINT FK_WorkItemWorkflowStepHistory_ToStep FOREIGN KEY (ToWorkflowStepId) REFERENCES dbo.WorkflowSteps(Id)
)

GO
CREATE INDEX IX_WorkItemWorkflowStepHistory_WorkItemId ON dbo.WorkItemWorkflowStepHistory(WorkItemId, ChangedUtc);

GO
CREATE INDEX IX_WorkItemWorkflowStepHistory_TimeEntryId ON dbo.WorkItemWorkflowStepHistory(TimeEntryId);
