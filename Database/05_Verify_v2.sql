USE HucDoc;
GO
SELECT MAX(Version) AS Version FROM dbo.SchemaInfo;
SELECT Code,NameAr FROM dbo.Roles;
SELECT Code,NameAr FROM dbo.ReferenceTables;
SELECT Token,DataType,SourceKey FROM dbo.Variables;
SELECT COUNT(*) Students FROM dbo.Students;
SELECT COUNT(*) Templates FROM dbo.Templates;
SELECT COUNT(*) IssuedDocuments FROM dbo.IssuedDocuments;
