using Microsoft.EntityFrameworkCore;
namespace HucDoc.Models;
public sealed class Student
{
    public int Id
    {
        get; set;
    }
    public string? StudentNo
    {
        get; set;
    }
    public string NameAr { get; set; } = ""; public string? NameEn
    {
        get; set;
    }
    public string Gender { get; set; } = "Male"; public int? DepartmentId
    {
        get; set;
    }
    public int? ProvinceId
    {
        get; set;
    }
    public string? Stage
    {
        get; set;
    }
    public int? StudyTypeId
    {
        get; set;
    }
    public int? ExamRoundId
    {
        get; set;
    }
    public int? AdmissionChannelId
    {
        get; set;
    }
    public int? SchoolBranchId
    {
        get; set;
    }
    public string? StudyTypeAr
    {
        get; set;
    }
    public string? StudyTypeEn
    {
        get; set;
    }
    public string? AdmissionChannelAr
    {
        get; set;
    }
    public string? AdmissionChannelEn
    {
        get; set;
    }
    public decimal? SchoolAverage
    {
        get; set;
    }
    public string? SchoolBranchAr
    {
        get; set;
    }
    public string? SchoolBranchEn
    {
        get; set;
    }
    public string? SchoolGraduationYear
    {
        get; set;
    }
    public string? AdmissionYear
    {
        get; set;
    }
    public string? GraduationYear
    {
        get; set;
    }
    public int? FailedYears
    {
        get; set;
    }
    public string? SchoolCertificate
    {
        get; set;
    }
    public string? CertificateVerification
    {
        get; set;
    }
    public string? MedicalExam
    {
        get; set;
    }
    public string? Training
    {
        get; set;
    }
    public decimal? GPA
    {
        get; set;
    }
    public int? RankNo
    {
        get; set;
    }
    public int? GraduateCount
    {
        get; set;
    }
    public int? GradeScaleId
    {
        get; set;
    }
    public DateTime? BirthDate
    {
        get; set;
    }
    public string? Phone
    {
        get; set;
    }
    public string? Notes
    {
        get; set;
    }
    public bool Active { get; set; } = true;
    public int? StatusId
    {
        get; set;
    }
    public string? Stage1
    {
        get; set;
    }
    public string? Stage2
    {
        get; set;
    }
    public string? Stage3 { get; set; }
    public string? Stage4
    {
        get; set;
    }
    public string? Stage5
    {
        get; set;
    }
    public string? Training2
    {
        get; set;
    }
    public string? Notes2
    {
        get; set;
    }
    public byte[] RowVersion { get; set; } = Array.Empty<byte>(); public DateTime CreatedAt { get; set; } = DateTime.UtcNow; public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
public sealed class Department
{
    public string? SpecialtyAr
    {
        get; set;
    }
    public string? SpecialtyEn
    {
        get; set;
    }
    public string? StudySystem
    {
        get; set;
    }
    public int? Stages
    {
        get; set;
    }
    public int? Terms
    {
        get; set;
    }
    public string? StudyOptions
    {
        get; set;
    }
    public string? Requirements
    {
        get; set;
    }
    public string? TrainingRules
    {
        get; set;
    }
    public string? WeightRules
    {
        get; set;
    }
    public int Id
    {
        get; set;
    }
    public string NameAr { get; set; } = ""; public string NameEn { get; set; } = ""; public string? Code
    {
        get; set;
    }
    public string? CollegeAr
    {
        get; set;
    }
    public string? CollegeEn
    {
        get; set;
    }
    public string? DegreeAr
    {
        get; set;
    }
    public string? DegreeEn
    {
        get; set;
    }
    public bool Active { get; set; } = true;
}
public sealed class Province
{
    public int Id
    {
        get; set;
    }
    public string NameAr { get; set; } = ""; public string NameEn { get; set; } = ""; public bool Active { get; set; } = true;
}
public sealed class GradeScale
{
    public int Id
    {
        get; set;
    }
    public string NameAr { get; set; } = ""; public string NameEn { get; set; } = ""; public decimal MinScore
    {
        get; set;
    }
    public decimal MaxScore
    {
        get; set;
    }
    public bool Active { get; set; } = true;
}
public sealed class Subject
{
    public int Id
    {
        get; set;
    }
    public int DepartmentId
    {
        get; set;
    }
    public string? Stage
    {
        get; set;
    }
    public string? Semester
    {
        get; set;
    }
    public string? CourseCode
    {
        get; set;
    }
    public string NameAr { get; set; } = ""; public string? NameEn
    {
        get; set;
    }
    public decimal? Credits
    {
        get; set;
    }
    public int SortOrder
    {
        get; set;
    }
}
public sealed class Course
{
    public byte[] GradeRevision {get;set;} = Array.Empty<byte>();
    public string? RoundName
    {
        get; set;
    }
    public string? CourseStatus
    {
        get; set;
    }
    public string? Remarks
    {
        get; set;
    }
    public int Id
    {
        get; set;
    }
    public int StudentId
    {
        get; set;
    }
    public string? AcademicYear
    {
        get; set;
    }
    public string? Stage
    {
        get; set;
    }
    public string? Semester
    {
        get; set;
    }
    public string? CourseCode
    {
        get; set;
    }
    public string NameAr { get; set; } = ""; public string? NameEn
    {
        get; set;
    }
    public decimal? Credits
    {
        get; set;
    }
    public decimal? Score
    {
        get; set;
    }
    public string? GradeAr
    {
        get; set;
    }
    public string? GradeEn
    {
        get; set;
    }
    public int SortOrder
    {
        get; set;
    }
}
public sealed class Signatory
{
    public int Id
    {
        get; set;
    }
    public string NameAr { get; set; } = ""; public string? NameEn
    {
        get; set;
    }
    public string? TitleAr
    {
        get; set;
    }
    public string? TitleEn
    {
        get; set;
    }
    public int? AcademicTitleId
    {
        get; set;
    }
    public int? PositionId
    {
        get; set;
    }
    public DateTime? EffectiveFrom
    {
        get; set;
    }
    public DateTime? EffectiveTo
    {
        get; set;
    }
    public byte[]? Signature
    {
        get; set;
    }
    public string? SignatureMime
    {
        get; set;
    }
    public bool Active { get; set; } = true;
}
public sealed class ReferenceTable
{
    public int Id
    {
        get; set;
    }
    public string Code { get; set; } = ""; public string NameAr { get; set; } = ""; public string NameEn { get; set; } = ""; public bool Active { get; set; } = true;
}
public sealed class ReferenceValue
{
    public int Id
    {
        get; set;
    }
    public int TableId
    {
        get; set;
    }
    public string Code { get; set; } = ""; public string NameAr { get; set; } = ""; public string NameEn { get; set; } = ""; public int SortOrder
    {
        get; set;
    }
    public bool Active { get; set; } = true;
}
public sealed class DocumentType
{
    public bool RequireReview { get; set; }
    public int Id
    {
        get; set;
    }
    public string Code { get; set; } = ""; public string NameAr { get; set; } = ""; public string NameEn { get; set; } = ""; public bool Active { get; set; } = true;
}
public sealed class GenderRule
{
    public int Id
    {
        get; set;
    }
    public string Code { get; set; } = ""; public string Label { get; set; } = ""; public string MaleText { get; set; } = ""; public string FemaleText { get; set; } = ""; public string Language { get; set; } = "ar"; public bool Active { get; set; } = true;
}
public sealed class AuditEntry
{
    public long Id
    {
        get; set;
    }
    public int? UserId
    {
        get; set;
    }
    public string ActionName { get; set; } = ""; public string? Details
    {
        get; set;
    }
    public DateTime HappenedAt { get; set; } = DateTime.UtcNow;
}
public sealed class GeneralField
{
    public int Id
    {
        get; set;
    }
    public string NameAr { get; set; } = ""; public string? ValueAr
    {
        get; set;
    }
    public string? ValueEn
    {
        get; set;
    }
    public bool Active { get; set; } = true;
}
public sealed class Auditor
{
    public int Id
    {
        get; set;
    }
    public string NameAr { get; set; } = ""; public string? NameEn
    {
        get; set;
    }
    public int DepartmentId
    {
        get; set;
    }
    public int DocumentTypeId
    {
        get; set;
    }
    public string Duty { get; set; } = ""; public int Slot
    {
        get; set;
    }
    public bool Active { get; set; } = true;
}
public sealed class HucDocContext : DbContext
{
    readonly string cs;
    public HucDocContext(string connectionString) => cs = connectionString;
    protected override void OnConfiguring(DbContextOptionsBuilder b) => b.UseSqlServer(cs);
    public DbSet<Student> Students => Set<Student>(); public DbSet<ReferenceTable> ReferenceTables => Set<ReferenceTable>(); public DbSet<ReferenceValue> ReferenceValues => Set<ReferenceValue>(); public DbSet<AuditEntry> AuditEntries => Set<AuditEntry>();
    public static readonly IReadOnlyDictionary<string, Type> CatalogTypes = new Dictionary<string, Type>
    {
        ["Students"] = typeof(Student),
        ["Departments"] = typeof(Department),
        ["Provinces"] = typeof(Province),
        ["GradeScales"] = typeof(GradeScale),
        ["Auditors"] = typeof(Auditor),
        ["GeneralFields"] = typeof(GeneralField),
        ["Subjects"] = typeof(Subject),
        ["Courses"] = typeof(Course),
        ["Signatories"] = typeof(Signatory),
        ["ReferenceTables"] = typeof(ReferenceTable),
        ["ReferenceValues"] = typeof(ReferenceValue),
        ["DocumentTypes"] = typeof(DocumentType),
        ["GenderRules"] = typeof(GenderRule)
    };
    protected override void OnModelCreating(ModelBuilder b)
    {
        foreach (var (name, type) in CatalogTypes)
        {
            b.Entity(type).ToTable(name, "dbo").HasKey("Id");
            b.Entity(type).Property("Id").ValueGeneratedOnAdd();
        }
        b.Entity<AuditEntry>().ToTable("AuditLog", "dbo").HasKey(x => x.Id);
        b.Entity<Student>().Property(x => x.RowVersion).IsRowVersion();
        b.Entity<Student>().Property(x => x.GPA).HasPrecision(6, 2);
        b.Entity<Student>().Property(x => x.SchoolAverage).HasPrecision(6, 2);
        b.Entity<GradeScale>().Property(x => x.MinScore).HasPrecision(6, 2);
        b.Entity<GradeScale>().Property(x => x.MaxScore).HasPrecision(6, 2);
        b.Entity<Course>().Property(x => x.GradeRevision).IsRowVersion();
        b.Entity<Course>().Property(x => x.Score).HasPrecision(6, 2);
        b.Entity<Course>().Property(x => x.Credits).HasPrecision(8, 2);
    }
}
