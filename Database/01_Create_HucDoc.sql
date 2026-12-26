-- Run using SSMS as a database administrator. Creates a separate database only.
USE master;
GO
IF DB_ID(N'HucDoc') IS NULL EXEC(N'CREATE DATABASE [HucDoc]');
GO
USE HucDoc;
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
