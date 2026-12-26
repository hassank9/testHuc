USE HucDoc;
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
