CREATE TABLE dbo.ActivityCategories
(
 Id INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_ActivityCategories PRIMARY KEY,
 Name NVARCHAR(120) COLLATE Latin1_General_100_CI_AS NOT NULL,
 CategoryKindId INT NULL,
 CreatedDate DATETIME NOT NULL DEFAULT GETUTCDATE(),
 CreatedBy NVARCHAR(120) NOT NULL DEFAULT 'AUTO',
 UpdatedDate DATETIME NOT NULL DEFAULT GETUTCDATE(),
 UpdatedBy NVARCHAR(120) NOT NULL DEFAULT 'AUTO',
 CONSTRAINT UQ_ActivityCategories_Name UNIQUE(Name),
 CONSTRAINT CK_ActivityCategories_Name CHECK(LEN(LTRIM(RTRIM(Name))) > 0),
 CONSTRAINT FK_ActivityCategories_ActivityCategoryKinds FOREIGN KEY (CategoryKindId) REFERENCES dbo.ActivityCategoryKinds(Id)
)

GO
CREATE INDEX IX_ActivityCategories_CategoryKindId ON dbo.ActivityCategories(CategoryKindId);
