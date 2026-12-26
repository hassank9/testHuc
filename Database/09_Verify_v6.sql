USE HucDoc;
GO
SELECT MAX(Version) DatabaseVersion FROM dbo.SchemaInfo;
SELECT OBJECT_ID('dbo.Graduates') AS GraduatesTable,OBJECT_ID('dbo.DocumentRequests') AS RequestsTable,OBJECT_ID('dbo.RequestEvents') AS EventsTable;
SELECT COL_LENGTH('dbo.Students','Stage3') AS Stage3Bytes,COL_LENGTH('dbo.DocumentTypes','RequireReview') AS ReviewPolicyBytes,COL_LENGTH('dbo.IssuedDocuments','PdfContent') AS PdfContentBytes;
SELECT Code,NameAr FROM dbo.Permissions WHERE Code IN ('Issue.Review','Issue.Approve','Graduates.Approve');
SELECT COUNT(*) AS Students FROM dbo.Students;
SELECT COUNT(*) AS Graduates FROM dbo.Graduates;
SELECT COUNT(*) AS Requests FROM dbo.DocumentRequests;
