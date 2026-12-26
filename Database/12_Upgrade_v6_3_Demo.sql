-- HucDoc 6.3/6.4: schema 8, non-destructive upgrade from schema 7.
USE HucDoc_Demo;
GO
SET XACT_ABORT ON;
BEGIN TRY
 BEGIN TRAN;
 DECLARE @v int=(SELECT MAX(Version) FROM dbo.SchemaInfo WITH(UPDLOCK,HOLDLOCK));
 IF @v IS NULL OR @v NOT IN (7,8) THROW 51000,N'يجب تحديث القاعدة إلى المخطط 7 أولاً',1;
 IF @v=7
 BEGIN
   IF COL_LENGTH('dbo.Templates','PersonScope') IS NULL
   BEGIN
     EXEC(N'ALTER TABLE dbo.Templates ADD PersonScope varchar(12) NOT NULL CONSTRAINT DF_Templates_PersonScope DEFAULT ''All'';');
     EXEC(N'UPDATE t SET PersonScope=CASE WHEN d.Code=N''StudyProof'' THEN ''Students'' WHEN d.Code IN(N''Graduation'',N''GraduationRank'',N''Certificate'',N''RankCertificate'',N''Transcript'') THEN ''Graduates'' ELSE ''All'' END FROM dbo.Templates t LEFT JOIN dbo.DocumentTypes d ON d.Id=t.DocumentTypeId;');
   END;
   IF NOT EXISTS(SELECT 1 FROM sys.check_constraints WHERE parent_object_id=OBJECT_ID('dbo.Templates') AND name='CK_Templates_PersonScope')
     EXEC(N'ALTER TABLE dbo.Templates WITH CHECK ADD CONSTRAINT CK_Templates_PersonScope CHECK(PersonScope IN (''All'',''Students'',''Graduates''));');
   IF COL_LENGTH('dbo.Courses','GradeRevision') IS NULL
     EXEC(N'ALTER TABLE dbo.Courses ADD GradeRevision rowversion;');
 END;
 IF COL_LENGTH('dbo.Templates','PersonScope') IS NULL OR NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID('dbo.Courses') AND name='GradeRevision' AND system_type_id=189)
    THROW 51001,N'مكونات المخطط 8 غير مكتملة. لا تستعمل سكربت إنشاء جديد؛ راجع المسؤول.',1;
 IF @v=7 INSERT dbo.SchemaInfo VALUES(8);
 COMMIT;
END TRY
BEGIN CATCH
 IF @@TRANCOUNT>0 ROLLBACK;
 THROW;
END CATCH;
GO
SELECT MAX(Version) DatabaseVersion FROM dbo.SchemaInfo;
