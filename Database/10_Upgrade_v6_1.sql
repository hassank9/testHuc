-- HucDoc 6.1 / schema 7. Existing data and historical links are preserved.
USE HucDoc;
GO
SET XACT_ABORT ON;
BEGIN TRY
 BEGIN TRAN;
 DECLARE @v int=(SELECT MAX(Version) FROM dbo.SchemaInfo WITH(UPDLOCK,HOLDLOCK));
 IF @v=7 BEGIN COMMIT; SELECT 7 DatabaseVersion; RETURN; END;
 IF @v<>6 OR @v IS NULL THROW 51000,N'يجب تحديث القاعدة إلى الإصدار 6 أولاً',1;
 DECLARE @fk sysname, @num int;
 SELECT @num=COUNT(*), @fk=MAX(f.name)
 FROM sys.foreign_keys f JOIN sys.foreign_key_columns fc ON f.object_id=fc.constraint_object_id
 WHERE f.parent_object_id=OBJECT_ID(N'dbo.Graduates') AND f.referenced_object_id=OBJECT_ID(N'dbo.UniversityOrders')
 AND COL_NAME(fc.parent_object_id,fc.parent_column_id)=N'OrderId' AND COL_NAME(fc.referenced_object_id,fc.referenced_column_id)=N'Id';
 IF @num<>1 THROW 51000,N'علاقة الأمر الجامعي غير متوقعة؛ لم يتم تعديل القاعدة',1;
 DECLARE @sql nvarchar(500)=N'ALTER TABLE dbo.Graduates DROP CONSTRAINT '+QUOTENAME(@fk)+N';';
 EXEC sys.sp_executesql @sql;
 ALTER TABLE dbo.Graduates ALTER COLUMN OrderId int NULL;
 ALTER TABLE dbo.Graduates WITH CHECK ADD CONSTRAINT FK_Graduates_UniversityOrders_OrderId FOREIGN KEY(OrderId) REFERENCES dbo.UniversityOrders(Id);
 INSERT dbo.SchemaInfo VALUES(7);
 COMMIT;
END TRY
BEGIN CATCH
 IF @@TRANCOUNT>0 ROLLBACK;
 THROW;
END CATCH;
GO
SELECT MAX(Version) DatabaseVersion FROM dbo.SchemaInfo;
