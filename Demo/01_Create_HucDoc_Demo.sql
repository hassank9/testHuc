:ON ERROR EXIT
USE master;
GO
IF DB_ID(N'HucDoc_Demo') IS NOT NULL THROW 51000,N'قاعدة HucDoc_Demo موجودة. لا تستبدلها؛ استخدمها أو اطلب من مدير SQL حذف نسخة اختبار فقط بعد النسخ الاحتياطي.',1;
GO

-- Run using SSMS as a database administrator. Creates a separate database only.
USE master;
GO
IF DB_ID(N'HucDoc_Demo') IS NULL EXEC(N'CREATE DATABASE [HucDoc_Demo]');
GO
USE [HucDoc_Demo];
GO
IF OBJECT_ID(N'dbo.SchemaInfo', N'U') IS NULL
BEGIN
 SET XACT_ABORT ON;
 BEGIN TRANSACTION;
 CREATE TABLE dbo.SchemaInfo (Version int NOT NULL PRIMARY KEY);
 INSERT dbo.SchemaInfo VALUES (1);
 CREATE TABLE dbo.Departments (
   Id int IDENTITY PRIMARY KEY, NameAr nvarchar(150) NOT NULL, NameEn nvarchar(150) NOT NULL,
   Code nvarchar(30) NULL, CollegeAr nvarchar(150) NULL, CollegeEn nvarchar(150) NULL,
   DegreeAr nvarchar(150) NULL, DegreeEn nvarchar(150) NULL, Active bit NOT NULL DEFAULT 1);
 CREATE TABLE dbo.Provinces (Id int IDENTITY PRIMARY KEY, NameAr nvarchar(150) NOT NULL UNIQUE, NameEn nvarchar(150) NOT NULL UNIQUE, Active bit NOT NULL DEFAULT 1);
 CREATE TABLE dbo.GradeScales (Id int IDENTITY PRIMARY KEY, NameAr nvarchar(100) NOT NULL, NameEn nvarchar(100) NOT NULL, MinScore decimal(6,2) NOT NULL, MaxScore decimal(6,2) NOT NULL, Active bit NOT NULL DEFAULT 1, CHECK (MinScore >= 0 AND MaxScore <=100 AND MinScore <= MaxScore));
 CREATE TABLE dbo.Students (
   Id int IDENTITY PRIMARY KEY, StudentNo nvarchar(60) NULL, NameAr nvarchar(220) NOT NULL, NameEn nvarchar(220) NULL,
   DepartmentId int NULL REFERENCES dbo.Departments(Id), ProvinceId int NULL REFERENCES dbo.Provinces(Id),
   Stage nvarchar(50) NULL, StudyTypeAr nvarchar(100) NULL, StudyTypeEn nvarchar(100) NULL,
   AdmissionChannelAr nvarchar(100) NULL, AdmissionChannelEn nvarchar(100) NULL,
   SchoolAverage decimal(6,2) NULL CHECK (SchoolAverage BETWEEN 0 AND 100),
   SchoolBranchAr nvarchar(100) NULL, SchoolBranchEn nvarchar(100) NULL,
   SchoolGraduationYear nvarchar(30) NULL, AdmissionYear nvarchar(30) NULL, GraduationYear nvarchar(30) NULL,
   Gender nvarchar(12) NOT NULL CHECK(Gender IN (N'Male',N'Female')),
   FailedYears int NULL CHECK(FailedYears>=0), SchoolCertificate nvarchar(200) NULL, CertificateVerification nvarchar(200) NULL,
   MedicalExam nvarchar(200) NULL, Training nvarchar(200) NULL, GPA decimal(6,2) NULL CHECK(GPA BETWEEN 0 AND 100),
   RankNo int NULL CHECK(RankNo>0), GraduateCount int NULL CHECK(GraduateCount>0), GradeScaleId int NULL REFERENCES dbo.GradeScales(Id),
   BirthDate date NULL, Phone nvarchar(50) NULL, Notes nvarchar(max) NULL, Active bit NOT NULL DEFAULT 1,
   CreatedAt datetime2 NOT NULL DEFAULT SYSUTCDATETIME(), UpdatedAt datetime2 NOT NULL DEFAULT SYSUTCDATETIME(),
   CHECK(RankNo IS NULL OR GraduateCount IS NULL OR RankNo <= GraduateCount));
 CREATE UNIQUE INDEX UX_Students_StudentNo ON dbo.Students(StudentNo) WHERE StudentNo IS NOT NULL;
 CREATE INDEX IX_Students_NameAr ON dbo.Students(NameAr);
 CREATE INDEX IX_Students_Department ON dbo.Students(DepartmentId);
 CREATE TABLE dbo.Courses (Id int IDENTITY PRIMARY KEY, StudentId int NOT NULL REFERENCES dbo.Students(Id),
  AcademicYear nvarchar(30) NULL, Stage nvarchar(40) NULL, Semester nvarchar(30) NULL, CourseCode nvarchar(40) NULL,
  NameAr nvarchar(180) NOT NULL, NameEn nvarchar(180) NULL, Credits decimal(8,2) NULL CHECK(Credits>=0), Score decimal(6,2) NULL CHECK(Score BETWEEN 0 AND 100),
  GradeAr nvarchar(80) NULL, GradeEn nvarchar(80) NULL, SortOrder int NOT NULL DEFAULT 0);
 CREATE INDEX IX_Courses_Student ON dbo.Courses(StudentId,SortOrder);
 CREATE TABLE dbo.Signatories (Id int IDENTITY PRIMARY KEY, NameAr nvarchar(180) NOT NULL, NameEn nvarchar(180) NULL, TitleAr nvarchar(180) NULL, TitleEn nvarchar(180) NULL, Active bit NOT NULL DEFAULT 1);
 CREATE TABLE dbo.Settings (KeyName nvarchar(80) PRIMARY KEY, ValueText nvarchar(max) NOT NULL);
 INSERT dbo.Settings VALUES (N'InstitutionAr',N'كلية الحسين (ع) الجامعة'),(N'InstitutionEn',N'Al-Hussein University College'),(N'AddressAr',N''),(N'AddressEn',N'');
 CREATE TABLE dbo.AppUsers (Id int IDENTITY PRIMARY KEY, UserName nvarchar(80) NOT NULL UNIQUE, DisplayName nvarchar(150) NOT NULL, PasswordHash varbinary(32) NOT NULL, Salt varbinary(32) NOT NULL,
  RoleName nvarchar(20) NOT NULL CHECK(RoleName IN (N'Admin',N'Editor',N'Viewer')), Active bit NOT NULL DEFAULT 1);
 CREATE TABLE dbo.Templates (Id int IDENTITY PRIMARY KEY, Name nvarchar(180) NOT NULL, Language nvarchar(2) NOT NULL CHECK(Language IN (N'ar',N'en')), OriginalName nvarchar(260) NOT NULL,
  Content varbinary(max) NOT NULL, Active bit NOT NULL DEFAULT 1, CreatedAt datetime2 NOT NULL DEFAULT SYSUTCDATETIME());
 CREATE TABLE dbo.TemplateFields (Id int IDENTITY PRIMARY KEY, TemplateId int NOT NULL REFERENCES dbo.Templates(Id) ON DELETE CASCADE,
  Token nvarchar(120) NOT NULL, Label nvarchar(180) NOT NULL, SourceKey nvarchar(120) NOT NULL DEFAULT N'manual',
  DefaultText nvarchar(max) NULL, MaleText nvarchar(max) NULL, FemaleText nvarchar(max) NULL, Required bit NOT NULL DEFAULT 1,
  UNIQUE(TemplateId,Token));
 CREATE TABLE dbo.Serials (YearNo int PRIMARY KEY, LastNo int NOT NULL);
 CREATE TABLE dbo.IssuedDocuments (Id int IDENTITY PRIMARY KEY, DocumentNo nvarchar(80) NOT NULL UNIQUE,
  StudentId int NULL REFERENCES dbo.Students(Id), StudentName nvarchar(220) NOT NULL,
  TemplateId int NOT NULL REFERENCES dbo.Templates(Id), TemplateName nvarchar(180) NOT NULL, IssueDate date NOT NULL,
  IssuedBy int NOT NULL REFERENCES dbo.AppUsers(Id), SnapshotJson nvarchar(max) NOT NULL, Content varbinary(max) NOT NULL,
  Status nvarchar(20) NOT NULL DEFAULT N'Issued' CHECK(Status IN(N'Issued',N'Void')), VoidReason nvarchar(500) NULL,
  CreatedAt datetime2 NOT NULL DEFAULT SYSUTCDATETIME());
 CREATE INDEX IX_Issued_Student ON dbo.IssuedDocuments(StudentId,IssueDate);
 CREATE TABLE dbo.AuditLog (Id bigint IDENTITY PRIMARY KEY, UserId int NULL REFERENCES dbo.AppUsers(Id), ActionName nvarchar(100) NOT NULL,
  Details nvarchar(1000) NULL, HappenedAt datetime2 NOT NULL DEFAULT SYSUTCDATETIME());
 INSERT dbo.Provinces(NameAr,NameEn) VALUES
 (N'بغداد',N'Baghdad'),(N'البصرة',N'Basra'),(N'كربلاء',N'Karbala'),(N'النجف',N'Najaf'),(N'بابل',N'Babylon'),(N'واسط',N'Wasit'),(N'ذي قار',N'Dhi Qar'),(N'ميسان',N'Maysan'),(N'المثنى',N'Muthanna'),(N'القادسية',N'Al-Qadisiyah'),(N'ديالى',N'Diyala'),(N'الأنبار',N'Al-Anbar'),(N'صلاح الدين',N'Saladin'),(N'نينوى',N'Nineveh'),(N'كركوك',N'Kirkuk'),(N'أربيل',N'Erbil'),(N'دهوك',N'Duhok'),(N'السليمانية',N'Sulaymaniyah'),(N'حلبجة',N'Halabja');
 -- Initial examples only. Confirm thresholds/translation with university regulations.
 INSERT dbo.GradeScales(NameAr,NameEn,MinScore,MaxScore) VALUES
 (N'امتياز',N'Excellent',90,100),(N'جيد جداً',N'Very Good',80,89.99),(N'جيد',N'Good',70,79.99),(N'متوسط',N'Fair',60,69.99),(N'مقبول',N'Pass',50,59.99),(N'راسب',N'Fail',0,49.99);
 COMMIT;
END;
GO
SELECT Version FROM dbo.SchemaInfo;

GO

-- HucDoc v2: additive migration for a database created by 01_Create_HucDoc.sql.
-- BACK UP the existing HucDoc database before running. Run once as DBA in SSMS.
USE [HucDoc_Demo];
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

GO

-- HucDoc v3: preserves existing templates and all records. Back up first.
USE [HucDoc_Demo];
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

GO

USE [HucDoc_Demo];
GO
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULL_DFLT_ON ON;
SET ANSI_PADDING ON;
SET ANSI_WARNINGS ON;
SET CONCAT_NULL_YIELDS_NULL ON;
SET ARITHABORT ON;
SET NUMERIC_ROUNDABORT OFF;
SET XACT_ABORT ON;
BEGIN TRY
 BEGIN TRAN;
 IF (SELECT MAX(Version) FROM dbo.SchemaInfo WITH(UPDLOCK,HOLDLOCK))=5
 BEGIN
  IF COL_LENGTH('dbo.Students','Stage3') IS NULL
    EXEC(N'ALTER TABLE dbo.Students ADD Stage3 nvarchar(100) NULL;');
  COMMIT;
  SELECT 5 DatabaseVersion;
  RETURN;
 END;
 IF ISNULL((SELECT MAX(Version) FROM dbo.SchemaInfo),0)<>3 THROW 51000,'Expected schema 3',1;
 ALTER TABLE dbo.Students ADD Training2 nvarchar(200), Stage1 nvarchar(100), Stage2 nvarchar(100), Stage3 nvarchar(100), Stage4 nvarchar(100), Stage5 nvarchar(100), StatusId int REFERENCES dbo.ReferenceValues(Id), Notes2 nvarchar(max);
 ALTER TABLE dbo.Courses ADD RoundName nvarchar(100), CourseStatus nvarchar(100), Remarks nvarchar(500);
 ALTER TABLE dbo.Departments ADD SpecialtyAr nvarchar(200),SpecialtyEn nvarchar(200),StudySystem nvarchar(120),Stages int,Terms int,StudyOptions nvarchar(300),Requirements nvarchar(max),TrainingRules nvarchar(max),WeightRules nvarchar(500);
 INSERT dbo.ReferenceTables(Code,NameAr,NameEn) VALUES ('StudentStates',N'حالات الطلبة','Student states'),('OrderTypes',N'أنواع الأوامر الجامعية','Order types');
 INSERT dbo.ReferenceValues(TableId,Code,NameAr,NameEn,SortOrder)
 SELECT t.Id,v.c,v.a,v.e,v.n FROM dbo.ReferenceTables t JOIN (VALUES
 ('StudentStates','Current',N'مستمر بالدراسة','Current',1),('StudentStates','Deferred',N'مؤجل','Deferred',2),('StudentStates','Failed',N'راسب','Failed',3),('StudentStates','Transferred',N'منقول','Transferred',4),('StudentStates','Closed',N'مرقن القيد','Closed',5),('StudentStates','Ready',N'مستوفٍ لمتطلبات التخرج','Eligible',6),('StudentStates','Graduate',N'خريج','Graduate',7),
 ('OrderTypes','Admission',N'قبول','Admission',1),('OrderTypes','Graduation',N'تخرج','Graduation',2),('OrderTypes','Rank',N'تسلسل','Rank',3))v(t,c,a,e,n) ON t.Code=v.t;
 CREATE TABLE dbo.UniversityOrders(Id int IDENTITY PRIMARY KEY,TypeId int NOT NULL REFERENCES dbo.ReferenceValues(Id),OrderNo nvarchar(100) NOT NULL,OrderDate date NOT NULL,Subject nvarchar(400),Scan varbinary(max),Ext varchar(8),UNIQUE(TypeId,OrderNo,OrderDate));
 CREATE TABLE dbo.OrderStudents(OrderId int REFERENCES dbo.UniversityOrders(Id),StudentId int REFERENCES dbo.Students(Id),PRIMARY KEY(OrderId,StudentId));
 CREATE TABLE dbo.Graduates(
 StudentId int PRIMARY KEY REFERENCES dbo.Students(Id),NameAr nvarchar(220) NOT NULL,NameEn nvarchar(220),Photo varbinary(max),BirthAr nvarchar(250) NOT NULL,BirthEn nvarchar(250) NOT NULL,
 DepartmentId int NOT NULL REFERENCES dbo.Departments(Id),AdmissionYear nvarchar(30) NOT NULL,GraduationYear nvarchar(30) NOT NULL,StudyTypeId int NOT NULL REFERENCES dbo.ReferenceValues(Id),ExamRoundId int NOT NULL REFERENCES dbo.ReferenceValues(Id),
 GPA decimal(10,6) NOT NULL,RankNo int NOT NULL,FirstGPA decimal(10,6) NOT NULL,GraduateCount int NOT NULL,OrderId int NOT NULL REFERENCES dbo.UniversityOrders(Id),ApprovedBy int NOT NULL REFERENCES dbo.AppUsers(Id),ApprovedAt datetime2 NOT NULL DEFAULT SYSUTCDATETIME(),Revision rowversion,
 CHECK(GPA BETWEEN 0 AND 100 AND FirstGPA BETWEEN GPA AND 100 AND RankNo BETWEEN 1 AND GraduateCount AND (RankNo<>1 OR GPA=FirstGPA)));
 CREATE TABLE dbo.StudentEvents(Id int IDENTITY PRIMARY KEY,StudentId int REFERENCES dbo.Students(Id),StateId int REFERENCES dbo.ReferenceValues(Id),OrderId int REFERENCES dbo.UniversityOrders(Id),HappenedAt datetime2 DEFAULT SYSUTCDATETIME(),ByUser int REFERENCES dbo.AppUsers(Id));
 CREATE TABLE dbo.StudentFiles(Id int IDENTITY PRIMARY KEY,StudentId int NOT NULL REFERENCES dbo.Students(Id),Category nvarchar(100) NOT NULL,FileName nvarchar(260) NOT NULL,Content varbinary(max) NOT NULL,AddedAt datetime2 DEFAULT SYSUTCDATETIME(),AddedBy int REFERENCES dbo.AppUsers(Id),Replaces int REFERENCES dbo.StudentFiles(Id),CurrentFile bit DEFAULT 1);
 CREATE INDEX IX_Files ON dbo.StudentFiles(StudentId,CurrentFile,Category);
 CREATE TABLE dbo.FileRules(Id int IDENTITY PRIMARY KEY,DepartmentId int REFERENCES dbo.Departments(Id),ChannelId int REFERENCES dbo.ReferenceValues(Id),StudentId int REFERENCES dbo.Students(Id),Category nvarchar(100) NOT NULL);
 CREATE TABLE dbo.Subjects(Id int IDENTITY PRIMARY KEY,DepartmentId int NOT NULL REFERENCES dbo.Departments(Id),Stage nvarchar(40),Semester nvarchar(30),CourseCode nvarchar(40),NameAr nvarchar(180) NOT NULL,NameEn nvarchar(180),Credits decimal(8,2) CHECK(Credits>=0),SortOrder int NOT NULL);
 ALTER TABLE dbo.Templates ADD Removed bit NOT NULL DEFAULT 0,Audience varchar(10) NOT NULL DEFAULT 'All';
 CREATE TABLE dbo.Favourites(UserId int REFERENCES dbo.AppUsers(Id),TemplateId int REFERENCES dbo.Templates(Id),PRIMARY KEY(UserId,TemplateId));
 CREATE TABLE dbo.TemplateHistory(Id int IDENTITY PRIMARY KEY,TemplateId int REFERENCES dbo.Templates(Id),VersionNo int,Content varbinary(max),Mappings nvarchar(max),ByUser int REFERENCES dbo.AppUsers(Id),SavedAt datetime2 DEFAULT SYSUTCDATETIME());
 CREATE TABLE dbo.ArchiveFiles(Id int IDENTITY PRIMARY KEY,DocumentId int REFERENCES dbo.IssuedDocuments(Id),Content varbinary(max),Ext varchar(8),ByUser int REFERENCES dbo.AppUsers(Id),AddedAt datetime2 DEFAULT SYSUTCDATETIME());
 INSERT dbo.Permissions(Code,NameAr) VALUES ('Graduates.Approve',N'اعتماد التخرج'),('Files.View',N'عرض المرفقات'),('Files.Edit',N'إدارة المرفقات'),('Orders.Edit',N'إدارة الأوامر الجامعية');
 INSERT dbo.RolePermissions SELECT r.Id,p.Id FROM dbo.Roles r CROSS JOIN dbo.Permissions p WHERE r.Code='Admin' AND p.Code IN ('Graduates.Approve','Files.View','Files.Edit','Orders.Edit');
 INSERT dbo.DocumentTypes(Code,NameAr,NameEn) SELECT c,a,e FROM (VALUES ('StudyProof',N'تأييد استمرار بالدراسة','Enrolment confirmation'),('Graduation',N'وثيقة تخرج','Graduation document'),('GraduationRank',N'وثيقة تخرج بالمعدل والتسلسل','Ranked graduation document'))v(c,a,e) WHERE NOT EXISTS(SELECT 1 FROM dbo.DocumentTypes WHERE Code=v.c);
 ALTER TABLE dbo.IssuedDocuments ADD Recipient nvarchar(300),IssuedLanguage nvarchar(8),GraduateYear nvarchar(30),ProcessState nvarchar(80) NOT NULL DEFAULT N'معتمدة';
 CREATE TABLE dbo.GeneralFields(Id int IDENTITY PRIMARY KEY,NameAr nvarchar(180) NOT NULL,ValueAr nvarchar(500),ValueEn nvarchar(500),Active bit NOT NULL DEFAULT 1);
 CREATE TABLE dbo.Auditors(Id int IDENTITY PRIMARY KEY,NameAr nvarchar(180) NOT NULL,NameEn nvarchar(180),DepartmentId int NOT NULL REFERENCES dbo.Departments(Id),DocumentTypeId int NOT NULL REFERENCES dbo.DocumentTypes(Id),Duty nvarchar(100) NOT NULL,Slot int NOT NULL CHECK(Slot>0),Active bit NOT NULL DEFAULT 1);
 CREATE UNIQUE INDEX UX_Auditor ON dbo.Auditors(DepartmentId,DocumentTypeId,Slot) WHERE Active=1;
 INSERT dbo.SchemaInfo VALUES(5);
 COMMIT;
END TRY
BEGIN CATCH
 IF @@TRANCOUNT>0 ROLLBACK;
 THROW;
END CATCH;
GO
SELECT MAX(Version) DatabaseVersion FROM dbo.SchemaInfo;

GO

USE [HucDoc_Demo];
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

GO

-- HucDoc 6.1 / schema 7. Existing data and historical links are preserved.
USE [HucDoc_Demo];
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

GO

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

GO

USE [HucDoc_Demo];
GO
IF DB_NAME()<>N'HucDoc_Demo' OR (SELECT MAX(Version) FROM dbo.SchemaInfo)<>8 THROW 51000,N'قاعدة الاختبار غير جاهزة',1;
INSERT dbo.Settings(KeyName,ValueText) VALUES(N'DemoDatasetAllowed',N'1');
UPDATE dbo.Settings SET ValueText=N'جامعة افتراضية للتدريب فقط' WHERE KeyName=N'InstitutionAr';
UPDATE dbo.Settings SET ValueText=N'Demonstration University — TEST ONLY' WHERE KeyName=N'InstitutionEn';
UPDATE dbo.Settings SET ValueText=N'DEMO-' WHERE KeyName=N'NumberPrefix';
SELECT DB_NAME() DatabaseName,MAX(Version) DatabaseVersion FROM dbo.SchemaInfo;
GO
