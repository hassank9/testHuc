using System.Data;
namespace HucDoc;
public partial class MainWindow
{
    void EditGraduate(int? id)
    {
        user.Require("Graduates.Approve");
        var catalog=new Catalog("Graduates",id==null?"إضافة خريج سابق":"تعديل بيانات الخريج",new[]{
            Catalogs.F("NameAr","اسم الخريج بالعربية",required:true),
            Catalogs.F("NameEn","اسم الخريج بالإنجليزية","en"),
            Catalogs.F("Gender","الجنس","gender",true,def:"Male"),
            Catalogs.F("DepartmentId","القسم العلمي","lookup",true,"SELECT Id,NameAr Label FROM dbo.Departments WHERE Active=1 ORDER BY NameAr"),
            Catalogs.F("BirthAr","سنة التولد والمحافظة (عربي)",required:true),
            Catalogs.F("BirthEn","سنة التولد والمحافظة (English)","en",true),
            Catalogs.F("AdmissionYear","سنة القبول",required:true),
            Catalogs.F("GraduationYear","سنة التخرج",required:true),
            Catalogs.F("StudyTypeId","نوع الدراسة","lookup",true,Catalogs.RefLookup("StudyTypes")),
            Catalogs.F("ExamRoundId","الدور","lookup",true,Catalogs.RefLookup("ExamRounds")),
            Catalogs.F("GPA","معدل الخريج","decimal",true),
            Catalogs.F("RankNo","تسلسل الخريج","int",true),
            Catalogs.F("FirstGPA","معدل الأول","decimal",true),
            Catalogs.F("GraduateCount","مجموع الخريجين","int",true),
            Catalogs.F("OrderId","الأمر الجامعي وتاريخه (اختياري)","lookup",false,"SELECT o.Id,CONCAT(o.OrderNo,' / ',CONVERT(char(10),o.OrderDate,23),' - ',o.Subject) Label FROM dbo.UniversityOrders o JOIN dbo.ReferenceValues v ON v.Id=o.TypeId JOIN dbo.ReferenceTables t ON t.Id=v.TableId WHERE t.Code='OrderTypes' AND v.Code='Graduation' ORDER BY o.OrderDate DESC"),
            Catalogs.F("Photo","الصورة الشخصية (اختيارية)","image",wide:true)
        },Array.Empty<(string,string)>(),"");
        var row=id==null?null:db.Query("SELECT g.*,s.Gender,s.RowVersion StudentRevision FROM dbo.Graduates g JOIN dbo.Students s ON s.Id=g.StudentId WHERE g.StudentId=@i",("@i",id)).AsEnumerable().Single();
        var result=Forms.Edit(db,catalog,row==null?null:Db.ToMap(row),map =>
        {
            var avg=(decimal)map["GPA"]!; var high=(decimal)map["FirstGPA"]!; var rank=(int)map["RankNo"]!; var count=(int)map["GraduateCount"]!;
            if(avg<0||high>100||avg>high||rank<1||rank>count||(rank==1&&avg!=high)||decimal.Round(avg,6)!=avg||decimal.Round(high,6)!=high)
                throw new ArgumentException("تأكد من المعدل والتسلسل ومعدل الأول ومجموع الخريجين.");
            foreach(var k in new[]{"AdmissionYear","GraduationYear"}) if(Db.Str(map[k]).Length>30) throw new ArgumentException("السنة طويلة.");
            using var c=db.Open(); using var tx=c.BeginTransaction(IsolationLevel.Serializable);
            var args=map.Select(pair=>("@"+pair.Key, pair.Key switch {
                "OrderId" => (object?)Db.Typed(SqlDbType.Int,pair.Value),
                "Photo" => Db.Typed(SqlDbType.VarBinary,pair.Value,-1),
                "NameEn" => Db.Typed(SqlDbType.NVarChar,pair.Value,220),
                _ => pair.Value
            })).ToList();
            args.Add(("@u",user.Id)); args.Add(("@id",Db.Typed(SqlDbType.Int,id)));args.Add(("@rev",Db.Typed(SqlDbType.Binary,row?["Revision"],8)));args.Add(("@sr",Db.Typed(SqlDbType.Binary,row?["StudentRevision"],8)));
            using var cmd=Db.Command(c,@"DECLARE @state int=(SELECT v.Id FROM dbo.ReferenceValues v JOIN dbo.ReferenceTables t ON t.Id=v.TableId WHERE t.Code='StudentStates' AND v.Code='Graduate');
     IF @state IS NULL THROW 51001,N'حالة خريج غير معرفة',1;
     IF @OrderId IS NOT NULL AND NOT EXISTS(SELECT 1 FROM dbo.UniversityOrders o JOIN dbo.ReferenceValues v ON v.Id=o.TypeId JOIN dbo.ReferenceTables t ON t.Id=v.TableId WHERE o.Id=@OrderId AND t.Code='OrderTypes' AND v.Code='Graduation') THROW 51001,N'يجب اختيار أمر تخرج',1;
     IF @id IS NULL BEGIN
     INSERT dbo.Students(NameAr,NameEn,Gender,DepartmentId,StudyTypeId,AdmissionYear,StatusId) VALUES(@NameAr,@NameEn,@Gender,@DepartmentId,@StudyTypeId,@AdmissionYear,@state);
     SET @id=CONVERT(int,SCOPE_IDENTITY());
     INSERT dbo.Graduates(StudentId,NameAr,NameEn,Photo,BirthAr,BirthEn,DepartmentId,AdmissionYear,GraduationYear,StudyTypeId,ExamRoundId,GPA,RankNo,FirstGPA,GraduateCount,OrderId,ApprovedBy)
     VALUES(@id,@NameAr,@NameEn,@Photo,@BirthAr,@BirthEn,@DepartmentId,@AdmissionYear,@GraduationYear,@StudyTypeId,@ExamRoundId,@GPA,@RankNo,@FirstGPA,@GraduateCount,@OrderId,@u);
     END ELSE BEGIN
     UPDATE dbo.Graduates SET NameAr=@NameAr,NameEn=@NameEn,Photo=@Photo,BirthAr=@BirthAr,BirthEn=@BirthEn,DepartmentId=@DepartmentId,AdmissionYear=@AdmissionYear,GraduationYear=@GraduationYear,StudyTypeId=@StudyTypeId,ExamRoundId=@ExamRoundId,GPA=@GPA,RankNo=@RankNo,FirstGPA=@FirstGPA,GraduateCount=@GraduateCount,OrderId=@OrderId WHERE StudentId=@id AND Revision=@rev;
     IF @@ROWCOUNT<>1 THROW 51001,N'تغير السجل؛ أعد فتحه',1;
     UPDATE dbo.Students SET NameAr=@NameAr,NameEn=@NameEn,Gender=@Gender,DepartmentId=@DepartmentId,StudyTypeId=@StudyTypeId,AdmissionYear=@AdmissionYear,UpdatedAt=SYSUTCDATETIME() WHERE Id=@id AND RowVersion=@sr;
     IF @@ROWCOUNT<>1 THROW 51001,N'تغير السجل الدراسي؛ أعد فتحه',1;
     END;
     IF @OrderId IS NOT NULL AND NOT EXISTS(SELECT 1 FROM dbo.OrderStudents WHERE OrderId=@OrderId AND StudentId=@id) INSERT dbo.OrderStudents VALUES(@OrderId,@id);
     INSERT dbo.StudentEvents(StudentId,StateId,OrderId,ByUser) VALUES(@id,@state,@OrderId,@u);
     SELECT @id;",tx,args.ToArray());
            int saved=Convert.ToInt32(cmd.ExecuteScalar());
            Db.Audit(c,tx,user.Id,id==null?"Historical graduate created":"Graduate corrected",saved.ToString());
            tx.Commit();
        });
        if(result!=null) GraduatesPage();
    }
}
