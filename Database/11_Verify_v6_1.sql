USE HucDoc;
GO
SELECT MAX(Version) AS DatabaseVersion FROM dbo.SchemaInfo;
SELECT name, is_nullable FROM sys.columns WHERE object_id=OBJECT_ID(N'dbo.Graduates') AND name=N'OrderId';
SELECT name,is_disabled,is_not_trusted FROM sys.foreign_keys WHERE parent_object_id=OBJECT_ID(N'dbo.Graduates') AND referenced_object_id=OBJECT_ID(N'dbo.UniversityOrders');
SELECT COUNT(*) AS AllGraduates,COUNT(OrderId) AS WithOrder,COUNT(*)-COUNT(OrderId) AS WithoutOrder FROM dbo.Graduates;
