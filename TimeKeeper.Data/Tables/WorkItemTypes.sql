CREATE TABLE dbo.WorkItemTypes
(
 Id INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_WorkItemTypes PRIMARY KEY,
 Name NVARCHAR(120) COLLATE Latin1_General_100_CI_AS NOT NULL,
 Description NVARCHAR(1000) NULL,
 Icon NVARCHAR(120) NULL,
 IsEnabled BIT NOT NULL,
 WorkflowId INT NULL,
 CategoryId INT NULL,
 CreatedDate DATETIME NOT NULL DEFAULT GETUTCDATE(),
 CreatedBy NVARCHAR(120) NOT NULL DEFAULT 'AUTO',
 UpdatedDate DATETIME NOT NULL DEFAULT GETUTCDATE(),
 UpdatedBy NVARCHAR(120) NOT NULL DEFAULT 'AUTO',
 CONSTRAINT UQ_WorkItemTypes_Name UNIQUE(Name),
 CONSTRAINT CK_WorkItemTypes_Name CHECK(LEN(LTRIM(RTRIM(Name))) > 0),
 CONSTRAINT FK_WorkItemTypes_Workflows FOREIGN KEY (WorkflowId) REFERENCES dbo.Workflows(Id),
 CONSTRAINT FK_WorkItemTypes_ActivityCategories FOREIGN KEY (CategoryId) REFERENCES dbo.ActivityCategories(Id)
)

GO
CREATE INDEX IX_WorkItemTypes_WorkflowId ON dbo.WorkItemTypes(WorkflowId);

GO
CREATE INDEX IX_WorkItemTypes_CategoryId ON dbo.WorkItemTypes(CategoryId);
