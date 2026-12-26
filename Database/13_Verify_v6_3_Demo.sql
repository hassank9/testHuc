USE HucDoc_Demo;
GO
SELECT MAX(Version) DatabaseVersion FROM dbo.SchemaInfo;
SELECT PersonScope,COUNT(*) Templates FROM dbo.Templates GROUP BY PersonScope;
SELECT c.name,t.name DataType FROM sys.columns c JOIN sys.types t ON c.user_type_id=t.user_type_id WHERE c.object_id=OBJECT_ID('dbo.Courses') AND c.name='GradeRevision';
