-- HucDoc v2: additive migration for a database created by 01_Create_HucDoc.sql.
-- BACK UP the existing HucDoc database before running. Run once as DBA in SSMS.
USE HucDoc;
GO
SET XACT_ABORT ON;
GO
IF NOT EXISTS(SELECT 1 FROM dbo.SchemaInfo WHERE Version=2)
BEGIN
BEGIN TRANSACTION;
CREATE TABLE dbo.ReferenceTables(Id int IDENTITY PRIMARY KEY, Code nvarchar(80) NOT NULL UNIQUE, NameAr nvarchar(150) NOT NULL,NameEn nvarchar(150) NOT NULL,Active bit NOT NULL DEFAULT 1);
CREATE TABLE dbo.ReferenceValues(Id int IDENTITY PRIMARY KEY, TableId int NOT NULL REFERENCES dbo.ReferenceTables(Id),Code nvarchar(80) NOT NULL,NameAr nvarchar(200) NOT NULL,NameEn nvarchar(200) NOT NULL,SortOrder int NOT NULL DEFAULT 0,Active bit NOT NULL DEFAULT 1,UNIQUE(TableId,Code));
INSERT dbo.ReferenceTables(Code,NameAr,NameEn) VALUES(N'StudyTypes',N'أنواع الدراسة',N'Study types'),(N'ExamRounds',N'الأدوار',N'Exam rounds'),(N'AcademicTitles',N'الألقاب العلمية',N'Academic titles'),(N'Positions',N'المناصب الإدارية',N'Administrative positions'),(N'AdmissionChannels',N'قنوات القبول',N'Admission channels'),(N'SchoolBranches',N'فروع الإعدادية',N'School branches');
INSERT dbo.ReferenceValues(TableId,Code,NameAr,NameEn,SortOrder)
SELECT t.Id,v.Code,v.Ar,v.En,v.Ord FROM dbo.ReferenceTables t JOIN (VALUES
(N'StudyTypes',N'Morning',N'صباحي',N'Morning',1),(N'StudyTypes',N'Evening',N'مسائي',N'Evening',2),
(N'ExamRounds',N'First',N'الدور الأول',N'First round',1),(N'ExamRounds',N'Second',N'الدور الثاني',N'Second round',2),
(N'AcademicTitles',N'Professor',N'أستاذ',N'Professor',1),(N'AcademicTitles',N'AssistantProfessor',N'أستاذ مساعد',N'Assistant Professor',2),(N'AcademicTitles',N'Lecturer',N'مدرس',N'Lecturer',3),(N'AcademicTitles',N'AssistantLecturer',N'مدرس مساعد',N'Assistant Lecturer',4),
(N'Positions',N'Dean',N'عميد الكلية',N'Dean',1),(N'Positions',N'Registrar',N'مدير التسجيل',N'Registrar',2),(N'Positions',N'Head',N'رئيس القسم',N'Head of department',3),
(N'AdmissionChannels',N'General',N'القبول العام',N'General admission',1),(N'SchoolBranches',N'Scientific',N'العلمي',N'Scientific',1),(N'SchoolBranches',N'Literary',N'الأدبي',N'Literary',2)
) v(Tbl,Code,Ar,En,Ord) ON v.Tbl=t.Code;
ALTER TABLE dbo.Students ADD StudyTypeId int NULL REFERENCES dbo.ReferenceValues(Id), ExamRoundId int NULL REFERENCES dbo.ReferenceValues(Id), AdmissionChannelId int NULL REFERENCES dbo.ReferenceValues(Id), SchoolBranchId int NULL REFERENCES dbo.ReferenceValues(Id), RowVersion rowversion;
EXEC(N'UPDATE s SET StudyTypeId=v.Id FROM dbo.Students s JOIN dbo.ReferenceValues v ON v.NameAr=s.StudyTypeAr JOIN dbo.ReferenceTables t ON t.Id=v.TableId AND t.Code=N''StudyTypes'';');
ALTER TABLE dbo.Signatories ADD AcademicTitleId int NULL REFERENCES dbo.ReferenceValues(Id), PositionId int NULL REFERENCES dbo.ReferenceValues(Id), EffectiveFrom date NULL,EffectiveTo date NULL,Signature varbinary(max) NULL,SignatureMime nvarchar(30) NULL;
EXEC(N'ALTER TABLE dbo.Signatories ADD CONSTRAINT CK_Signatory_Dates CHECK(EffectiveTo IS NULL OR EffectiveFrom IS NULL OR EffectiveTo>=EffectiveFrom);');
CREATE TABLE dbo.DocumentTypes(Id int IDENTITY PRIMARY KEY, NameAr nvarchar(150) NOT NULL,NameEn nvarchar(150) NOT NULL,Code nvarchar(50) NOT NULL UNIQUE,Active bit NOT NULL DEFAULT 1);
INSERT dbo.DocumentTypes(NameAr,NameEn,Code) VALUES(N'تأييد تخرج',N'Graduation certificate',N'Certificate'),(N'تأييد تخرج مع معدل وتسلسل',N'Graduation certificate with rank',N'RankCertificate'),(N'كشف درجات',N'Transcript',N'Transcript'),(N'وثائق أخرى',N'Other',N'Other');
ALTER TABLE dbo.Templates ADD DocumentTypeId int NULL REFERENCES dbo.DocumentTypes(Id),VersionNo int NOT NULL CONSTRAINT DF_Templates_Version DEFAULT 1;
EXEC(N'UPDATE dbo.Templates SET DocumentTypeId=(SELECT Id FROM dbo.DocumentTypes WHERE Code=N''Other'');');
DECLARE @constraint sysname;
SELECT @constraint=name FROM sys.check_constraints WHERE parent_object_id=OBJECT_ID(N'dbo.Templates') AND definition LIKE N'%Language%';
IF @constraint IS NOT NULL
BEGIN
 DECLARE @dropSql nvarchar(max);
 SET @dropSql=N'ALTER TABLE dbo.Templates DROP CONSTRAINT '+QUOTENAME(@constraint);
 EXEC sys.sp_executesql @dropSql;
END;
ALTER TABLE dbo.Templates ADD CONSTRAINT CK_Templates_Language2 CHECK(Language IN(N'ar',N'en',N'bi'));
CREATE TABLE dbo.GenderRules(Id int IDENTITY PRIMARY KEY, Code nvarchar(100) NOT NULL UNIQUE,Label nvarchar(150) NOT NULL, MaleText nvarchar(max) NOT NULL,FemaleText nvarchar(max) NOT NULL,Language nvarchar(2) NOT NULL,Active bit NOT NULL DEFAULT 1);
INSERT dbo.GenderRules(Code,Label,MaleText,FemaleText,Language) VALUES
(N'Student',N'الطالب/الطالبة',N'الطالب',N'الطالبة',N'ar'),(N'Mentioned',N'المذكور/المذكورة',N'المذكور',N'المذكورة',N'ar'),(N'Graduated',N'تخرج/تخرجت',N'تخرج',N'تخرجت',N'ar'),(N'Holder',N'الحاصل/الحاصلة',N'الحاصل',N'الحاصلة',N'ar'),(N'PronounAr',N'هو/هي',N'هو',N'هي',N'ar'),(N'PronounEn',N'He/She',N'He',N'She',N'en'),(N'PossessiveEn',N'His/Her',N'His',N'Her',N'en');
CREATE TABLE dbo.Variables(Id int IDENTITY PRIMARY KEY,Token nvarchar(120) NOT NULL UNIQUE,Label nvarchar(180) NOT NULL,DataType nvarchar(30) NOT NULL,Language nvarchar(2) NOT NULL DEFAULT N'bi',SourceKey nvarchar(120) NOT NULL DEFAULT N'manual',DefaultText nvarchar(max) NULL,ReferenceTableId int NULL REFERENCES dbo.ReferenceTables(Id),GenderRuleId int NULL REFERENCES dbo.GenderRules(Id),LinkedToken nvarchar(120) NULL,Expression nvarchar(1000) NULL,Options nvarchar(max) NULL,Required bit NOT NULL DEFAULT 1,Active bit NOT NULL DEFAULT 1);
CREATE TABLE dbo.TemplateVariables(Id int IDENTITY PRIMARY KEY,TemplateId int NOT NULL REFERENCES dbo.Templates(Id),VariableId int NULL REFERENCES dbo.Variables(Id),Token nvarchar(120) NOT NULL,Label nvarchar(180) NOT NULL,DataType nvarchar(30) NOT NULL DEFAULT N'text',Language nvarchar(2) NOT NULL DEFAULT N'bi',SourceKey nvarchar(120) NOT NULL DEFAULT N'manual',DefaultText nvarchar(max) NULL,ReferenceTableId int NULL REFERENCES dbo.ReferenceTables(Id),GenderRuleId int NULL REFERENCES dbo.GenderRules(Id),LinkedToken nvarchar(120) NULL,Expression nvarchar(1000) NULL,Options nvarchar(max) NULL,MaleText nvarchar(max) NULL,FemaleText nvarchar(max) NULL,Required bit NOT NULL DEFAULT 1,SortOrder int NOT NULL DEFAULT 0,UNIQUE(TemplateId,Token));
INSERT dbo.TemplateVariables(TemplateId,Token,Label,SourceKey,DefaultText,MaleText,FemaleText,Required,SortOrder)
SELECT TemplateId,Token,Label,SourceKey,DefaultText,MaleText,FemaleText,Required,Id FROM dbo.TemplateFields;
CREATE TABLE dbo.TemplateSignatories(Id int IDENTITY PRIMARY KEY,TemplateId int NOT NULL REFERENCES dbo.Templates(Id),Slot int NOT NULL CHECK(Slot BETWEEN 1 AND 3),SignatoryId int NULL REFERENCES dbo.Signatories(Id),PositionId int NULL REFERENCES dbo.ReferenceValues(Id), UNIQUE(TemplateId,Slot));
CREATE TABLE dbo.Roles(Id int IDENTITY PRIMARY KEY,Code nvarchar(80) NOT NULL UNIQUE,NameAr nvarchar(150) NOT NULL,Active bit NOT NULL DEFAULT 1,SystemRole bit NOT NULL DEFAULT 0);
CREATE TABLE dbo.Permissions(Id int IDENTITY PRIMARY KEY,Code nvarchar(80) NOT NULL UNIQUE,NameAr nvarchar(150) NOT NULL);
CREATE TABLE dbo.RolePermissions(RoleId int NOT NULL REFERENCES dbo.Roles(Id),PermissionId int NOT NULL REFERENCES dbo.Permissions(Id),PRIMARY KEY(RoleId,PermissionId));
INSERT dbo.Roles(Code,NameAr,SystemRole) VALUES(N'Admin',N'مدير النظام',1),(N'Registrar',N'موظف التسجيل',1),(N'Issuer',N'موظف إصدار الوثائق',1),(N'Archivist',N'موظف الأرشفة',1),(N'Viewer',N'عرض فقط',1),(N'Editor',N'محرر (الإصدار السابق)',1);
INSERT dbo.Permissions(Code,NameAr) VALUES
(N'Students.View',N'عرض الطلبة'),(N'Students.Edit',N'إضافة وتعديل الطلبة والدرجات'),(N'Students.Delete',N'حذف الطلبة والدرجات'),(N'Students.Import',N'استيراد Excel'),(N'References.Manage',N'إدارة الجداول المرجعية'),(N'Templates.View',N'عرض القوالب'),(N'Templates.Edit',N'إدارة القوالب والمتغيرات'),(N'Issue.Create',N'إصدار وثيقة'),(N'Issue.Batch',N'الإصدار الجماعي'),(N'Archive.View',N'عرض الأرشيف'),(N'Archive.Print',N'الطباعة والتصدير'),(N'Archive.Void',N'إلغاء الوثيقة'),(N'Signers.Manage',N'إدارة المخولين بالتوقيع'),(N'Users.Manage',N'إدارة المستخدمين والأدوار'),(N'Reports.View',N'عرض وتصدير التقارير'),(N'Audit.View',N'عرض النشاطات'),(N'Settings.Manage',N'إدارة إعدادات النظام'),(N'Backup.Run',N'إنشاء وجدولة النسخ'),(N'Backup.Restore',N'استعادة نسخة');
INSERT dbo.RolePermissions SELECT r.Id,p.Id FROM dbo.Roles r CROSS JOIN dbo.Permissions p WHERE r.Code=N'Admin'
OR(r.Code=N'Registrar' AND p.Code IN(N'Students.View',N'Students.Edit',N'Students.Import'))
OR(r.Code=N'Issuer' AND p.Code IN(N'Students.View',N'Templates.View',N'Issue.Create',N'Issue.Batch',N'Archive.View',N'Archive.Print'))
OR(r.Code=N'Archivist' AND p.Code IN(N'Archive.View',N'Archive.Print',N'Reports.View'))
OR(r.Code=N'Viewer' AND p.Code IN(N'Students.View',N'Templates.View',N'Archive.View'))
OR(r.Code=N'Editor' AND p.Code NOT IN(N'Users.Manage',N'Backup.Restore',N'Backup.Run',N'Settings.Manage',N'Audit.View',N'Archive.Void',N'Students.Delete'));
ALTER TABLE dbo.AppUsers ADD RoleId int NULL REFERENCES dbo.Roles(Id);
EXEC(N'UPDATE u SET RoleId=r.Id FROM dbo.AppUsers u JOIN dbo.Roles r ON r.Code=u.RoleName;');
ALTER TABLE dbo.IssuedDocuments ADD DepartmentId int NULL REFERENCES dbo.Departments(Id), DepartmentName nvarchar(150) NULL,DocumentTypeId int NULL REFERENCES dbo.DocumentTypes(Id),DocumentTypeName nvarchar(150) NULL,TemplateVersion int NOT NULL DEFAULT 1;
EXEC(N'UPDATE a SET DepartmentId=s.DepartmentId,DepartmentName=d.NameAr FROM dbo.IssuedDocuments a JOIN dbo.Students s ON s.Id=a.StudentId LEFT JOIN dbo.Departments d ON d.Id=s.DepartmentId;');
EXEC(N'UPDATE a SET DocumentTypeId=t.DocumentTypeId,DocumentTypeName=dt.NameAr FROM dbo.IssuedDocuments a JOIN dbo.Templates t ON t.Id=a.TemplateId LEFT JOIN dbo.DocumentTypes dt ON dt.Id=t.DocumentTypeId;');
INSERT dbo.Settings(KeyName,ValueText) SELECT v.K,v.Val FROM (VALUES(N'BackupDirectory',N'C:\SQLBackups'),(N'BackupEnabled',N'false'),(N'BackupTime',N'02:00'),(N'BackupLastDate',N''),(N'NumberPrefix',N''),(N'NumberDigits',N'6')) v(K,Val) WHERE NOT EXISTS(SELECT 1 FROM dbo.Settings s WHERE s.KeyName=v.K);
CREATE TABLE dbo.BackupHistory(Id int IDENTITY PRIMARY KEY,PathName nvarchar(1000) NOT NULL,RunAt datetime2 NOT NULL DEFAULT SYSDATETIME(),Success bit NOT NULL,Message nvarchar(1000) NULL);
INSERT dbo.Variables(Token,Label,DataType,Language,SourceKey,Required) VALUES
(N'StudentName_AR',N'اسم الطالب بالعربية',N'text',N'ar',N'student.NameAr',1),
(N'StudentName_EN',N'اسم الطالب بالإنجليزية',N'text',N'en',N'student.NameEn',1),
(N'StudentNo',N'الرقم الجامعي',N'text',N'bi',N'student.StudentNo',0),
(N'Department_AR',N'اسم القسم عربي',N'text',N'ar',N'student.DepartmentAr',1),
(N'Department_EN',N'اسم القسم English',N'text',N'en',N'student.DepartmentEn',1),
(N'Governorate_AR',N'المحافظة عربي',N'text',N'ar',N'student.ProvinceAr',0),
(N'Governorate_EN',N'المحافظة English',N'text',N'en',N'student.ProvinceEn',0),
(N'Grade_AR',N'التقدير عربي',N'text',N'ar',N'student.GradeAr',1),
(N'Grade_EN',N'التقدير English',N'text',N'en',N'student.GradeEn',1),
(N'GPA',N'المعدل',N'number',N'bi',N'student.GPA',1),
(N'Rank',N'التسلسل',N'number',N'bi',N'student.RankNo',1),
(N'GraduateCount',N'عدد الخريجين',N'number',N'bi',N'student.GraduateCount',1),
(N'ExamRound_AR',N'الدور عربي',N'text',N'ar',N'student.ExamRoundAr',0),
(N'ExamRound_EN',N'الدور English',N'text',N'en',N'student.ExamRoundEn',0),
(N'DocumentNo',N'عدد الوثيقة',N'text',N'bi',N'system.DocumentNo',1),
(N'DocumentDate',N'تاريخ الوثيقة',N'date',N'bi',N'system.IssueDate',1),
(N'Signature1',N'توقيع المخول الأول',N'image',N'bi',N'signer.Signature',0),
(N'Signature2',N'توقيع المخول الثاني',N'image',N'bi',N'signer2.Signature',0),
(N'Signature3',N'توقيع المخول الثالث',N'image',N'bi',N'signer3.Signature',0);
INSERT dbo.Variables(Token,Label,DataType,Language,SourceKey,GenderRuleId,Required)
SELECT Code,Label,N'text',Language,N'gender',Id,1 FROM dbo.GenderRules;


-- Readable compatibility views for the plan's logical table names; no duplicate storage.
EXEC(N'CREATE VIEW dbo.Governorates AS SELECT Id,NameAr,NameEn,Active FROM dbo.Provinces');
EXEC(N'CREATE VIEW dbo.Grades AS SELECT Id,NameAr,NameEn,MinScore,MaxScore,Active FROM dbo.GradeScales');
EXEC(N'CREATE VIEW dbo.StudyTypes AS SELECT v.Id,v.Code,v.NameAr,v.NameEn,v.Active,v.SortOrder FROM dbo.ReferenceValues v JOIN dbo.ReferenceTables t ON t.Id=v.TableId WHERE t.Code=N''StudyTypes''');
EXEC(N'CREATE VIEW dbo.ExamRounds AS SELECT v.Id,v.Code,v.NameAr,v.NameEn,v.Active,v.SortOrder FROM dbo.ReferenceValues v JOIN dbo.ReferenceTables t ON t.Id=v.TableId WHERE t.Code=N''ExamRounds''');
EXEC(N'CREATE VIEW dbo.AcademicTitles AS SELECT v.Id,v.Code,v.NameAr,v.NameEn,v.Active,v.SortOrder FROM dbo.ReferenceValues v JOIN dbo.ReferenceTables t ON t.Id=v.TableId WHERE t.Code=N''AcademicTitles''');
EXEC(N'CREATE VIEW dbo.AdministrativePositions AS SELECT v.Id,v.Code,v.NameAr,v.NameEn,v.Active,v.SortOrder FROM dbo.ReferenceValues v JOIN dbo.ReferenceTables t ON t.Id=v.TableId WHERE t.Code=N''Positions''');
EXEC(N'CREATE VIEW dbo.Users AS SELECT Id,UserName,DisplayName,RoleId,Active FROM dbo.AppUsers');
EXEC(N'CREATE VIEW dbo.AuditLogs AS SELECT Id,UserId,ActionName,Details,HappenedAt FROM dbo.AuditLog');

INSERT dbo.SchemaInfo VALUES(2);
COMMIT;
END
GO
SELECT MAX(Version) AS DatabaseVersion FROM dbo.SchemaInfo;
