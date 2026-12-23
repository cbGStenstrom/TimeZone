CREATE TABLE dbo.WorkflowStepRoles
(
 Id INT NOT NULL CONSTRAINT PK_WorkflowStepRoles PRIMARY KEY,
 Name NVARCHAR(60) COLLATE Latin1_General_100_CI_AS NOT NULL,
 CONSTRAINT UQ_WorkflowStepRoles_Name UNIQUE(Name),
 CONSTRAINT CK_WorkflowStepRoles_Name CHECK(LEN(LTRIM(RTRIM(Name))) > 0)
)
