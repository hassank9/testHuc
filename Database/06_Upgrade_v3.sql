-- HucDoc v3: preserves existing templates and all records. Back up first.
USE HucDoc;
GO
SET XACT_ABORT ON;
BEGIN TRY
 BEGIN TRANSACTION;
 IF NOT EXISTS(SELECT 1 FROM dbo.SchemaInfo WHERE Version=2)
  THROW 51000,'Install the v2 schema first (04_Upgrade_v2.sql).',1;
 IF COL_LENGTH('dbo.Templates','BoundContent') IS NULL
  ALTER TABLE dbo.Templates ADD BoundContent varbinary(max) NULL;
 IF NOT EXISTS(SELECT 1 FROM dbo.SchemaInfo WHERE Version=3)
  INSERT dbo.SchemaInfo(Version) VALUES(3);
 COMMIT;
END TRY
BEGIN CATCH
 IF @@TRANCOUNT > 0 ROLLBACK;
 THROW;
END CATCH;
SELECT MAX(Version) AS DatabaseVersion FROM dbo.SchemaInfo;
