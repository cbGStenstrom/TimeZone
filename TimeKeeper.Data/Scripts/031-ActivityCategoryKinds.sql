-- FEAT-031: Activity Category Kind. Idempotent; safe to run more than once.
-- Adds the dbo.ActivityCategoryKinds lookup (seeded) and the nullable dbo.ActivityCategories.CategoryKindId.
-- Existing categories get no Kind; users assign one in the Type Category Manager.
--
-- To add a Kind later: add a row to the seed below with the next unused Id, add the same
-- value to the CategoryKind enum in TimeKeeper.Domain, and map it in ActivityCapabilityPolicy.
SET XACT_ABORT ON;
BEGIN TRY
 BEGIN TRANSACTION;
 IF OBJECT_ID('dbo.ActivityCategoryKinds') IS NULL
 BEGIN
  CREATE TABLE dbo.ActivityCategoryKinds
  (
   Id INT NOT NULL CONSTRAINT PK_ActivityCategoryKinds PRIMARY KEY,
   Name NVARCHAR(60) COLLATE Latin1_General_100_CI_AS NOT NULL,
   CONSTRAINT UQ_ActivityCategoryKinds_Name UNIQUE(Name),
   CONSTRAINT CK_ActivityCategoryKinds_Name CHECK(LEN(LTRIM(RTRIM(Name))) > 0)
  );
 END;
 INSERT INTO dbo.ActivityCategoryKinds (Id, Name)
 SELECT v.Id, v.Name
 FROM (VALUES (1, N'Code'), (2, N'Meeting'), (3, N'TimeOff'), (4, N'Other')) AS v(Id, Name)
 WHERE NOT EXISTS (SELECT 1 FROM dbo.ActivityCategoryKinds k WHERE k.Id = v.Id);
 IF COL_LENGTH('dbo.ActivityCategories', 'CategoryKindId') IS NULL
  EXEC(N'ALTER TABLE dbo.ActivityCategories ADD CategoryKindId INT NULL;');
 IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = 'FK_ActivityCategories_ActivityCategoryKinds')
  EXEC(N'ALTER TABLE dbo.ActivityCategories ADD CONSTRAINT FK_ActivityCategories_ActivityCategoryKinds FOREIGN KEY (CategoryKindId) REFERENCES dbo.ActivityCategoryKinds(Id);');
 IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_ActivityCategories_CategoryKindId' AND object_id = OBJECT_ID('dbo.ActivityCategories'))
  EXEC(N'CREATE INDEX IX_ActivityCategories_CategoryKindId ON dbo.ActivityCategories(CategoryKindId);');
 COMMIT;
END TRY
BEGIN CATCH
 IF XACT_STATE() <> 0 ROLLBACK;
 THROW;
END CATCH;
