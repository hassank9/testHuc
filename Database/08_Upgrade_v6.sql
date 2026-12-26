USE HucDoc;
GO
SET XACT_ABORT ON;
BEGIN TRY
 BEGIN TRAN;
 DECLARE @v int=(SELECT MAX(Version) FROM dbo.SchemaInfo WITH(UPDLOCK,HOLDLOCK));
 IF @v=6 BEGIN COMMIT; SELECT 6 DatabaseVersion; RETURN; END;
 IF @v<>5 OR @v IS NULL THROW 51000,N'يجب تحديث القاعدة إلى الإصدار 5 أولاً',1;
 IF COL_LENGTH('dbo.Students','Stage3') IS NULL ALTER TABLE dbo.Students ADD Stage3 nvarchar(100) NULL;
 ALTER TABLE dbo.DocumentTypes ADD RequireReview bit NOT NULL CONSTRAINT DF_DocTypes_Review DEFAULT 0;
 ALTER TABLE dbo.IssuedDocuments ADD PdfContent varbinary(max) NULL;
 CREATE TABLE dbo.DocumentRequests(
 Id int IDENTITY PRIMARY KEY,TemplateId int NOT NULL REFERENCES dbo.Templates(Id),StudentId int NULL REFERENCES dbo.Students(Id),PersonName nvarchar(220) NOT NULL,
 Status varchar(20) NOT NULL CONSTRAINT CK_Request_State CHECK(Status IN ('Draft','Preparing','Review','Reviewed','Returned','Rejected','Cancelled','Issued')),
 Payload nvarchar(max) NOT NULL,CreatedBy int NOT NULL REFERENCES dbo.AppUsers(Id),ChangedBy int NOT NULL REFERENCES dbo.AppUsers(Id),
 CreatedAt datetime2 NOT NULL DEFAULT SYSUTCDATETIME(),UpdatedAt datetime2 NOT NULL DEFAULT SYSUTCDATETIME(),Reason nvarchar(500) NULL,
 IssuedId int NULL REFERENCES dbo.IssuedDocuments(Id),Revision rowversion);
 CREATE INDEX IX_Requests_Status ON dbo.DocumentRequests(Status,UpdatedAt);
 CREATE TABLE dbo.RequestEvents(Id bigint IDENTITY PRIMARY KEY,RequestId int NOT NULL REFERENCES dbo.DocumentRequests(Id),State varchar(20) NOT NULL,ByUser int NOT NULL REFERENCES dbo.AppUsers(Id),Reason nvarchar(500),HappenedAt datetime2 NOT NULL DEFAULT SYSUTCDATETIME());
 INSERT dbo.Permissions(Code,NameAr) VALUES('Issue.Review',N'تدقيق معاملات الوثائق'),('Issue.Approve',N'اعتماد معاملات الوثائق');
 INSERT dbo.RolePermissions SELECT r.Id,p.Id FROM dbo.Roles r CROSS JOIN dbo.Permissions p WHERE r.Code='Admin' AND p.Code IN ('Issue.Review','Issue.Approve');
 INSERT dbo.SchemaInfo VALUES(6);
 COMMIT;
END TRY
BEGIN CATCH
 IF @@TRANCOUNT>0 ROLLBACK;
 THROW;
END CATCH;
GO
SELECT MAX(Version) DatabaseVersion FROM dbo.SchemaInfo;
