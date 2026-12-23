-- FEAT-029: Activity Categories. Idempotent; safe to run more than once.
-- Adds dbo.ActivityCategories and the nullable dbo.WorkItemTypes.CategoryId.
-- Existing Activity Types stay uncategorized; no data is seeded.
SET XACT_ABORT ON;
BEGIN TRY
 BEGIN TRANSACTION;
 IF OBJECT_ID('dbo.ActivityCategories') IS NULL
 BEGIN
  CREATE TABLE dbo.ActivityCategories
  (
   Id INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_ActivityCategories PRIMARY KEY,
   Name NVARCHAR(120) COLLATE Latin1_General_100_CI_AS NOT NULL,
   CreatedDate DATETIME NOT NULL DEFAULT GETUTCDATE(),
   CreatedBy NVARCHAR(120) NOT NULL DEFAULT 'AUTO',
   UpdatedDate DATETIME NOT NULL DEFAULT GETUTCDATE(),
   UpdatedBy NVARCHAR(120) NOT NULL DEFAULT 'AUTO',
   CONSTRAINT UQ_ActivityCategories_Name UNIQUE(Name),
   CONSTRAINT CK_ActivityCategories_Name CHECK(LEN(LTRIM(RTRIM(Name))) > 0)
  );
 END;
 IF COL_LENGTH('dbo.WorkItemTypes', 'CategoryId') IS NULL
  EXEC(N'ALTER TABLE dbo.WorkItemTypes ADD CategoryId INT NULL;');
 IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = 'FK_WorkItemTypes_ActivityCategories')
  EXEC(N'ALTER TABLE dbo.WorkItemTypes ADD CONSTRAINT FK_WorkItemTypes_ActivityCategories FOREIGN KEY (CategoryId) REFERENCES dbo.ActivityCategories(Id);');
 IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_WorkItemTypes_CategoryId' AND object_id = OBJECT_ID('dbo.WorkItemTypes'))
  EXEC(N'CREATE INDEX IX_WorkItemTypes_CategoryId ON dbo.WorkItemTypes(CategoryId);');
 COMMIT;
END TRY
BEGIN CATCH
 IF XACT_STATE() <> 0 ROLLBACK;
 THROW;
END CATCH;
