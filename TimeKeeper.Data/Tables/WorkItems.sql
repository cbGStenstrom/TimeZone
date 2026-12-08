CREATE TABLE [dbo].[WorkItems]
(	ID INT NOT NULL PRIMARY KEY IDENTITY,
	ProjectID INT NOT NULL,
	WorkItemNumber INT NULL,
	ActivityNumber NVARCHAR(50) NULL,
	Title NVARCHAR(500) NOT NULL,
	IsOpen BIT NOT NULL DEFAULT 1,
	IsBillable BIT NOT NULL DEFAULT 0,
	IsInReview BIT NOT NULL DEFAULT 0,
	IsComplete BIT NOT NULL DEFAULT 0,
	IsDeployed BIT NOT NULL DEFAULT 0,
	ExcludeFromRollup BIT NOT NULL DEFAULT 0,
	ProductionVersion NVARCHAR(20) NULL,
	ReviewDate DATETIME NULL,
	WorkitemType INT NOT NULL,
	WorkflowStepId INT NULL,
	[Description] NVARCHAR(MAX),
	CreatedDate DATETIME NOT NULL DEFAULT GETDATE(),
	CreatedBy NVARCHAR(120) NOT NULL DEFAULT 'AUTO',
	UpdatedDate DATETIME NOT NULL DEFAULT GETDATE(),
	UpdatedBy NVARCHAR(120) NOT NULL DEFAULT 'AUTO',
    CONSTRAINT FK_WorkItems_WorkItemTypes FOREIGN KEY (WorkitemType) REFERENCES dbo.WorkItemTypes(Id),
    CONSTRAINT FK_WorkItems_WorkflowSteps FOREIGN KEY (WorkflowStepId) REFERENCES dbo.WorkflowSteps(Id),
    CONSTRAINT [FK_WorkItems_ToProjects] FOREIGN KEY ([ProjectID]) REFERENCES [Projects]([ID]) ON DELETE CASCADE
)

GO
CREATE INDEX IX_WorkItems_WorkitemType ON dbo.WorkItems(WorkitemType);

GO
CREATE INDEX IX_WorkItems_WorkflowStepId ON dbo.WorkItems(WorkflowStepId);
