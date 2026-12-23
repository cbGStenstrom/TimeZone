CREATE TABLE dbo.ActivityCategoryKinds
(
 Id INT NOT NULL CONSTRAINT PK_ActivityCategoryKinds PRIMARY KEY,
 Name NVARCHAR(60) COLLATE Latin1_General_100_CI_AS NOT NULL,
 CONSTRAINT UQ_ActivityCategoryKinds_Name UNIQUE(Name),
 CONSTRAINT CK_ActivityCategoryKinds_Name CHECK(LEN(LTRIM(RTRIM(Name))) > 0)
)
