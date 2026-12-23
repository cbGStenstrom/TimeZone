-- TECH-112: Fixed workflow step roles. Idempotent; safe to run more than once.
-- Existing workflow steps remain unassigned; no role is inferred from the step name.
SET XACT_ABORT ON;
BEGIN TRY
 BEGIN TRANSACTION;
 IF OBJECT_ID(N'dbo.WorkflowStepRoles', N'U') IS NULL
 BEGIN
  IF OBJECT_ID(N'dbo.WorkflowStepRoles') IS NOT NULL
  BEGIN
   ;THROW 51032, 'dbo.WorkflowStepRoles exists but is not a table.', 1;
  END;

  CREATE TABLE dbo.WorkflowStepRoles
  (
   Id INT NOT NULL CONSTRAINT PK_WorkflowStepRoles PRIMARY KEY,
   Name NVARCHAR(60) COLLATE Latin1_General_100_CI_AS NOT NULL,
   CONSTRAINT UQ_WorkflowStepRoles_Name UNIQUE(Name),
   CONSTRAINT CK_WorkflowStepRoles_Name CHECK(LEN(LTRIM(RTRIM(Name))) > 0)
  );
 END;

 IF COL_LENGTH(N'dbo.WorkflowStepRoles', N'Id') IS NULL
    OR COL_LENGTH(N'dbo.WorkflowStepRoles', N'Name') IS NULL
 BEGIN
  ;THROW 51032, 'dbo.WorkflowStepRoles is missing required Id or Name columns.', 1;
 END;

 DECLARE @ExpectedRoles TABLE (Id INT NOT NULL PRIMARY KEY, Name NVARCHAR(60) NOT NULL);
 INSERT INTO @ExpectedRoles (Id, Name)
 VALUES
  (1, N'Queued'),
  (2, N'In Progress'),
  (3, N'In Review'),
  (4, N'In Test'),
  (5, N'Done'),
  (6, N'Cancelled');

 IF EXISTS
 (
  SELECT 1
  FROM dbo.WorkflowStepRoles AS existing
  INNER JOIN @ExpectedRoles AS expected
   ON existing.Name COLLATE Latin1_General_100_CI_AS = expected.Name COLLATE Latin1_General_100_CI_AS
  WHERE existing.Id <> expected.Id
 )
 BEGIN
  ;THROW 51032, 'A system workflow role name is already assigned to a different Id; resolve the conflict before rerunning this script.', 1;
 END;

 UPDATE existing
 SET Name = expected.Name
 FROM dbo.WorkflowStepRoles AS existing
 INNER JOIN @ExpectedRoles AS expected ON expected.Id = existing.Id
 WHERE existing.Name COLLATE Latin1_General_100_BIN2 <> expected.Name COLLATE Latin1_General_100_BIN2;

 INSERT INTO dbo.WorkflowStepRoles (Id, Name)
 SELECT expected.Id, expected.Name
 FROM @ExpectedRoles AS expected
 WHERE NOT EXISTS (SELECT 1 FROM dbo.WorkflowStepRoles AS existing WHERE existing.Id = expected.Id);

 IF OBJECT_ID(N'dbo.WorkflowSteps', N'U') IS NULL
 BEGIN
  ;THROW 51032, 'dbo.WorkflowSteps must exist before applying workflow step roles.', 1;
 END;

 IF COL_LENGTH('dbo.WorkflowSteps', 'WorkflowStepRoleId') IS NULL
  EXEC(N'ALTER TABLE dbo.WorkflowSteps ADD WorkflowStepRoleId INT NULL;');
 IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = 'FK_WorkflowSteps_WorkflowStepRoles')
  EXEC(N'ALTER TABLE dbo.WorkflowSteps ADD CONSTRAINT FK_WorkflowSteps_WorkflowStepRoles FOREIGN KEY (WorkflowStepRoleId) REFERENCES dbo.WorkflowStepRoles(Id);');
 IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_WorkflowSteps_WorkflowStepRoleId' AND object_id = OBJECT_ID('dbo.WorkflowSteps'))
  EXEC(N'CREATE INDEX IX_WorkflowSteps_WorkflowStepRoleId ON dbo.WorkflowSteps(WorkflowStepRoleId);');
 COMMIT;
END TRY
BEGIN CATCH
 IF XACT_STATE() <> 0 ROLLBACK;
 THROW;
END CATCH;
