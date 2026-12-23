CREATE TABLE dbo.WorkflowSteps
(
 Id INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_WorkflowSteps PRIMARY KEY,
 WorkflowId INT NOT NULL,
 Name NVARCHAR(120) COLLATE Latin1_General_100_CI_AS NOT NULL,
 SortOrder INT NOT NULL,
 WorkflowStepRoleId INT NULL,
 CreatedDate DATETIME NOT NULL DEFAULT GETUTCDATE(),
 CreatedBy NVARCHAR(120) NOT NULL DEFAULT 'AUTO',
 UpdatedDate DATETIME NOT NULL DEFAULT GETUTCDATE(),
 UpdatedBy NVARCHAR(120) NOT NULL DEFAULT 'AUTO',
 CONSTRAINT FK_WorkflowSteps_Workflows FOREIGN KEY (WorkflowId) REFERENCES dbo.Workflows(Id) ON DELETE CASCADE,
 CONSTRAINT FK_WorkflowSteps_WorkflowStepRoles FOREIGN KEY (WorkflowStepRoleId) REFERENCES dbo.WorkflowStepRoles(Id),
 CONSTRAINT UQ_WorkflowSteps_Workflow_Name UNIQUE(WorkflowId, Name),
 CONSTRAINT UQ_WorkflowSteps_Workflow_SortOrder UNIQUE(WorkflowId, SortOrder),
 CONSTRAINT CK_WorkflowSteps_Name CHECK(LEN(LTRIM(RTRIM(Name))) > 0)
)
GO
CREATE INDEX IX_WorkflowSteps_WorkflowStepRoleId ON dbo.WorkflowSteps(WorkflowStepRoleId)
