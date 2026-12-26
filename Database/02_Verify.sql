USE HucDoc;
GO
SELECT Version FROM dbo.SchemaInfo;
SELECT COUNT(*) AS StudentCount FROM dbo.Students;
SELECT COUNT(*) AS TemplateCount FROM dbo.Templates;
SELECT COUNT(*) AS UserCount FROM dbo.AppUsers;
SELECT COUNT(*) AS ProvinceCount FROM dbo.Provinces;
SELECT * FROM dbo.GradeScales ORDER BY MinScore DESC;
