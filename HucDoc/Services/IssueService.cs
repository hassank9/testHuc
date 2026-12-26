using System.Data;
using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
namespace HucDoc;
public sealed record TemplateInfo(int Id, string Name, int? TypeId, string TypeName, string Language, int Version, byte[] Content, string PersonScope = "All", string Audience = "All")
{
    public static TemplateInfo Get(Db db, int id)
    {
        var t = db.Query("SELECT t.*,dt.NameAr TypeName FROM dbo.Templates t LEFT JOIN dbo.DocumentTypes dt ON dt.Id=t.DocumentTypeId WHERE t.Id=@i AND t.Active=1 AND t.Removed=0 AND (dt.Active=1 OR dt.Id IS NULL)", ("@i", id));
        if (t.Rows.Count != 1)
            throw new InvalidOperationException("القالب غير متاح.");
        var r = t.Rows[0];
        return new(id, Db.Str(r["Name"]), r["DocumentTypeId"] is int i ? i : null, Db.Str(r["TypeName"]), Db.Str(r["Language"]), (int)r["VersionNo"], (byte[])(r["BoundContent"] is DBNull ? r["Content"] : r["BoundContent"]),Db.Str(r["PersonScope"]),Db.Str(r["Audience"]));
    }
}
public sealed record IssueDraft(TemplateInfo Template, int? StudentId, string StudentName, int? DepartmentId, string DepartmentName, DateTime Date, string ManualNumber, List<Definition> Fields, Dictionary<string, string> Values, Dictionary<string, byte[]> Images, List<Dictionary<string, string>> Courses, string Recipient = "", int?[]? SignerIds = null, string FillMode = "mixed", string ManualNameEn = "", string ManualGender = "");
public sealed record IssueResult(int Id, string Number, byte[] Content);
public static class IssueService
{
    public static int?[] DefaultSigners(Db db, int templateId, DateTime date)
    {
        var slots = new int?[3];
        foreach (DataRow row in db.Query("SELECT * FROM dbo.TemplateSignatories WHERE TemplateId=@i", ("@i", templateId)).Rows)
        {
            int slot = (int)row["Slot"] - 1;
            var fixedId = row["SignatoryId"] as int?;
            var pos = row["PositionId"] as int?;
            if (fixedId != null && Convert.ToInt32(db.Scalar("SELECT COUNT(*) FROM dbo.Signatories WHERE Id=@i AND Active=1 AND (EffectiveFrom IS NULL OR EffectiveFrom<=@d) AND (EffectiveTo IS NULL OR EffectiveTo>=@d)", ("@i", fixedId), ("@d", date))) == 1)
                slots[slot] = fixedId;
            else if (pos != null)
                slots[slot] = db.Scalar("SELECT TOP(1) Id FROM dbo.Signatories WHERE PositionId=@p AND Active=1 AND (EffectiveFrom IS NULL OR EffectiveFrom<=@d) AND (EffectiveTo IS NULL OR EffectiveTo>=@d) ORDER BY EffectiveFrom DESC,Id DESC", ("@p", pos), ("@d", date)) as int?;
        }
        return slots;
    }
    public static Dictionary<string, string> Sources(Db db, int? studentId, int?[] signerIds, DateTime date, string manualName = "", string manualGender = "", int? docType = null)
    {
        foreach (var id in signerIds.Where(x => x != null))
            if (Convert.ToInt32(db.Scalar("SELECT COUNT(*) FROM dbo.Signatories WHERE Id=@i AND Active=1 AND (EffectiveFrom IS NULL OR EffectiveFrom<=@d) AND (EffectiveTo IS NULL OR EffectiveTo>=@d)", ("@i", id), ("@d", date))) != 1)
                throw new InvalidOperationException("أحد الموقعين غير نشط أو خارج فترة التكليف.");
        var s = Documents.Sources(db, studentId, signerIds[0], date, signerIds[1], signerIds[2]);
        foreach (DataRow f in db.Query("SELECT Id,ValueAr,ValueEn FROM dbo.GeneralFields WHERE Active=1").Rows)
            foreach (var l in new[] { "Ar", "En" })
                s["global." + f["Id"] + "." + l] = Db.Str(f["Value" + l]);
        if (studentId != null && docType != null)
            foreach (DataRow f in db.Query("SELECT a.Slot,a.NameAr,a.NameEn FROM dbo.Auditors a JOIN dbo.Students s ON s.DepartmentId=a.DepartmentId WHERE s.Id=@i AND a.DocumentTypeId=@t AND a.Active=1", ("@i", studentId), ("@t", docType)).Rows)
                foreach (var l in new[] { "Ar", "En" })
                    s["auditor." + f["Slot"] + "." + l] = Db.Str(f["Name" + l]);
        if (studentId == null)
        {
            s["student.NameAr"] = manualName;
            s["student.Gender"] = manualGender;
            s["student.GenderAr"] = manualGender == "Male" ? "ذكر" : manualGender == "Female" ? "أنثى" : "";
            s["student.GenderEn"] = manualGender;
        }
        return s;
    }
    public static Dictionary<string, byte[]> Images(Db db, IEnumerable<Definition> fields, int?[] signerIds, int? sid)
    {
        var result = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
        foreach (var d in fields.Where(x => x.SourceKey == "student.Photo"))
            if (sid != null && db.Scalar("SELECT Photo FROM dbo.Graduates WHERE StudentId=@i", ("@i", sid)) is byte[] photo)
            {
                ImageValue.Validate(photo);
                result[d.Token] = photo;
            }
        return result;
    }
    public static IssueDraft Draft(Db db, TemplateInfo template, int? sid, string manualName, DateTime date, string number, List<Definition> fields, Dictionary<string, string> vals, Dictionary<string, byte[]> imgs)
    {
        var audience = Db.Str(db.Scalar("SELECT Audience FROM dbo.Templates WHERE Id=@i", ("@i", template.Id)));
        if (audience is "Male" or "Female" && sid != null && Db.Str(db.Scalar("SELECT Gender FROM dbo.Students WHERE Id=@i", ("@i", sid))) != audience)
            throw new InvalidOperationException("جنس الطالب لا يتوافق مع القالب.");
        if(sid!=null && !DocumentPolicy.AllowsPerson(template.PersonScope,Convert.ToInt32(db.Scalar("SELECT COUNT(*) FROM dbo.Graduates WHERE StudentId=@i",("@i",sid)))>0))
            throw new ArgumentException("فئة السجل لا تتوافق مع القالب.");
        string name = manualName;
        int? deptId = null;
        string dept = "";
        if (sid != null)
        {
            var t = db.Query("SELECT s.NameAr,s.DepartmentId,d.NameAr Department FROM dbo.Students s LEFT JOIN dbo.Departments d ON d.Id=s.DepartmentId WHERE s.Id=@i AND s.Active=1", ("@i", sid));
            if (t.Rows.Count != 1)
                throw new InvalidOperationException("الطالب غير متاح.");
            var r = t.Rows[0];
            name = Db.Str(r["NameAr"]);
            deptId = r["DepartmentId"] as int?;
            dept = Db.Str(r["Department"]);
        }
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("اسم صاحب الوثيقة مطلوب.");
        return new(template, sid, name, deptId, dept, date.Date, number.Trim(), fields, vals, imgs, Documents.Courses(db, sid));
    }
    public static Dictionary<string, string> FinalValues(IssueDraft draft, string number, bool strict)
    {
        var vals = new Dictionary<string, string>(draft.Values, StringComparer.OrdinalIgnoreCase);
        foreach (var d in draft.Fields)
        {
            if (d.SourceKey == "system.DocumentNo")
                vals[d.Token] = number;
            else if (d.SourceKey == "system.IssueDate")
                vals[d.Token] = draft.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            if (d.DataType == "image")
                vals[d.Token] = "";
        }
        try{DynamicVariables.Evaluate(draft.Fields.Select(DynamicVariables.WithoutSignature).ToList(), vals);}
        catch when(!strict){foreach(var f in draft.Fields.Where(x=>x.SourceKey=="linked"||x.DataType is "calculated" or "conditional"))vals[f.Token]="";}
        foreach (var d in draft.Fields)
        {
            if(DocumentPolicy.HandSignature(d.SourceKey,d.Token)){vals[d.Token]="";continue;}
            string value = vals.GetValueOrDefault(d.Token) ?? "";
            if (strict && d.Required && (d.DataType == "image" ? !draft.Images.ContainsKey(d.Token) : string.IsNullOrWhiteSpace(value)))
                throw new ArgumentException("الحقل المطلوب: " + d.Label);
            if (strict && value.Length > 10000)
                throw new ArgumentException("قيمة طويلة جداً: " + d.Label);
            if (strict && value != "" && d.DataType == "number" && !decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out _))
                throw new ArgumentException("رقم غير صالح: " + d.Label);
            if (strict && value != "" && d.DataType == "date" && !DateTime.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
                throw new ArgumentException("تاريخ غير صالح: " + d.Label);
        }
        return vals;
    }
    public static IssueDraft Unsigned(IssueDraft draft)
    {
        var fields=draft.Fields.Select(DynamicVariables.WithoutSignature).ToList();
        var values=new Dictionary<string,string>(draft.Values,StringComparer.OrdinalIgnoreCase);
        var images=new Dictionary<string,byte[]>(draft.Images,StringComparer.OrdinalIgnoreCase);
        foreach(var f in fields.Where(f=>DocumentPolicy.HandSignature(f.SourceKey,f.Token))){values[f.Token]="";images.Remove(f.Token);}
        return draft with{Fields=fields,Values=values,Images=images};
    }
    public static string Fingerprint(IssueDraft draft)
    {
        draft=Unsigned(draft);
        var n = draft.ManualNumber == "" ? "PREVIEW" : draft.ManualNumber;
        var json = JsonSerializer.Serialize(new
        {
            Template = draft.Template.Id,
            draft.Template.Version,
            draft.Recipient, draft.SignerIds,
            draft.StudentId,
            draft.StudentName,
            draft.Date,
            Number = n,
            Fields = FinalValues(draft, n, true).OrderBy(x => x.Key).ToArray(),
            Courses = draft.Courses,
            Images = draft.Images.OrderBy(x => x.Key).Select(x => new { x.Key, Hash = Convert.ToHexString(SHA256.HashData(x.Value)) }).ToArray()
        });
        return Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(json)));
    }
    public static byte[] Preview(IssueDraft draft, bool strict = false)
    {
        draft=Unsigned(draft);
        var values=FinalValues(draft,draft.ManualNumber==""?"PREVIEW":draft.ManualNumber,strict);if(draft.ManualNumber=="")foreach(var field in draft.Fields.Where(f=>f.SourceKey=="system.DocumentNo"))values[field.Token]="";
        return Documents.Render(draft.Template.Content,values, draft.Courses, draft.Images, draft.Fields.Where(x=>x.DataType=="image").ToDictionary(x=>x.Token,x=>x.Options,StringComparer.OrdinalIgnoreCase));
    }
    public static byte[] DraftPreview(IssueDraft draft)
    {
        draft=Unsigned(draft);
        var values=FinalValues(draft,draft.ManualNumber,false);
        return Documents.Render(draft.Template.Content,values,draft.Courses,draft.Images,draft.Fields.Where(x=>x.DataType=="image").ToDictionary(x=>x.Token,x=>x.Options,StringComparer.OrdinalIgnoreCase),draftPreview:true);
    }
    public static List<IssueResult> Issue(Db db, UserSession user, IReadOnlyList<IssueDraft> drafts, int? requestId=null, byte[]? requestRev=null, bool resumeDirect=false)
    {
        if(requestId==null || resumeDirect) user.Require("Issue.Create");
        if(requestId!=null) {if(!resumeDirect)user.Require("Issue.Approve"); if(drafts.Count!=1||requestRev==null) throw new ArgumentException("معاملة غير صالحة.");}
        if (drafts.Count > 1)
            user.Require("Issue.Batch");
        if (drafts.Count == 0 || drafts.Count > 100)
            throw new ArgumentException("عدد الوثائق من 1 إلى 100.");
        string prefix = Db.Str(db.Scalar("SELECT ValueText FROM dbo.Settings WHERE KeyName=N'NumberPrefix'"));
        int digits = int.TryParse(Db.Str(db.Scalar("SELECT ValueText FROM dbo.Settings WHERE KeyName=N'NumberDigits'")), out var n) ? Math.Clamp(n, 3, 10) : 6;
        if (prefix.Length > 30)
            throw new ArgumentException("بادئة العدد طويلة.");
        drafts=drafts.Select(Unsigned).ToList();
        // Check every draft before allocating any official number.
        foreach (var draft in drafts)
            Preview(draft, true);
        using var c = db.Open();
        using var tx = c.BeginTransaction(IsolationLevel.Serializable);
        if(requestId!=null){
            using var rq=Db.Command(c,"SELECT COUNT(*) FROM dbo.DocumentRequests WITH(UPDLOCK,HOLDLOCK) WHERE Id=@i AND Revision=@r AND TemplateId=@t AND ((@direct=0 AND Status='Reviewed') OR (@direct=1 AND CreatedBy=@u AND Status IN ('Draft','Preparing','Returned')))",tx,("@i",requestId),("@r",requestRev),("@t",drafts[0].Template.Id),("@direct",resumeDirect),("@u",user.Id));
            if(Convert.ToInt32(rq.ExecuteScalar())!=1)throw new InvalidOperationException("تغيرت حالة المعاملة.");
        }
        var results = new List<IssueResult>();
        foreach (var draft in drafts)
        {
            // Ensure the template is still available and has not been deactivated.
            using (var active = Db.Command(c, "SELECT COUNT(*) FROM dbo.Templates t WITH(HOLDLOCK) LEFT JOIN dbo.DocumentTypes dt ON dt.Id=t.DocumentTypeId WHERE t.Id=@i AND t.Active=1 AND t.Removed=0 AND t.VersionNo=@v AND (dt.Active=1 OR dt.Id IS NULL)", tx, ("@i", draft.Template.Id), ("@v", draft.Template.Version)))
                if (Convert.ToInt32(active.ExecuteScalar()) != 1)
                    throw new InvalidOperationException("تغيرت نسخة القالب؛ أعد التعبئة.");
            // Scope and gender are checked again against the live record while holding the issue transaction.
            if(draft.StudentId is int sid)
            {
                using var match=Db.Command(c,@"SELECT COUNT(*) FROM dbo.Students s CROSS JOIN dbo.Templates t LEFT JOIN dbo.Graduates g ON g.StudentId=s.Id
 WHERE s.Id=@sid AND s.Active=1 AND t.Id=@i AND (t.PersonScope='All' OR (t.PersonScope='Students' AND g.StudentId IS NULL) OR (t.PersonScope='Graduates' AND g.StudentId IS NOT NULL)) AND (t.Audience='All' OR t.Audience=s.Gender)",tx,("@sid",sid),("@i",draft.Template.Id));
                if(Convert.ToInt32(match.ExecuteScalar())!=1)throw new InvalidOperationException("فئة أو جنس السجل لا يتوافق مع القالب الحالي.");
            }
            using(var policy=Db.Command(c,"SELECT ISNULL(d.RequireReview,0) FROM dbo.Templates t LEFT JOIN dbo.DocumentTypes d ON d.Id=t.DocumentTypeId WHERE t.Id=@i",tx,("@i",draft.Template.Id)))
                if((requestId==null||resumeDirect) && Convert.ToBoolean(policy.ExecuteScalar()))throw new InvalidOperationException("نوع الوثيقة يتطلب التدقيق. احفظها كمسودة ثم أرسلها للتدقيق.");
            var number = draft.ManualNumber;
            if (number == "")
            {
                using var get = Db.Command(c, "SELECT LastNo FROM dbo.Serials WITH(UPDLOCK,HOLDLOCK) WHERE YearNo=@y", tx, ("@y", draft.Date.Year));
                var last = get.ExecuteScalar();
                int next = last == null ? 1 : checked(Convert.ToInt32(last) + 1);
                while (true)
                {
                    number = prefix + draft.Date.Year + "/" + next.ToString("D" + digits, CultureInfo.InvariantCulture);
                    using var check = Db.Command(c, "SELECT COUNT(*) FROM dbo.IssuedDocuments WITH(UPDLOCK,HOLDLOCK) WHERE DocumentNo=@n", tx, ("@n", number));
                    if (Convert.ToInt32(check.ExecuteScalar()) == 0)
                        break;
                    next = checked(next + 1);
                }
                using var set = Db.Command(c, last == null ? "INSERT dbo.Serials(YearNo,LastNo) VALUES(@y,@n)" : "UPDATE dbo.Serials SET LastNo=@n WHERE YearNo=@y", tx, ("@y", draft.Date.Year), ("@n", next));
                set.ExecuteNonQuery();
            }
            if (number.Length > 80)
                throw new ArgumentException("عدد الوثيقة طويل.");
            var values = FinalValues(draft, number, true);
            var rendered = Documents.Render(draft.Template.Content, values, draft.Courses, draft.Images, draft.Fields.Where(x=>x.DataType=="image").ToDictionary(x=>x.Token,x=>x.Options,StringComparer.OrdinalIgnoreCase));
            var snapshot = JsonSerializer.Serialize(new
            {
                Fields = values,
                SignerIds = draft.SignerIds,
                Courses = draft.Courses,
                ImageHashes = draft.Images.ToDictionary(x => x.Key, x => Convert.ToHexString(SHA256.HashData(x.Value))),
                draft.StudentName,
                draft.DepartmentName,
                draft.Template.Id,
                draft.Template.Version,
                draft.Date,
                DocumentNo = number
            });
            using var insert = Db.Command(c, "INSERT dbo.IssuedDocuments(DocumentNo,StudentId,StudentName,TemplateId,TemplateName,IssueDate,IssuedBy,SnapshotJson,Content,DepartmentId,DepartmentName,DocumentTypeId,DocumentTypeName,TemplateVersion,Recipient,IssuedLanguage,GraduateYear) OUTPUT INSERTED.Id VALUES(@n,@sid,@s,@t,@tn,@d,@u,@j,@b,@di,@dn,@ty,@tyn,@v,@rec,@lang,(SELECT GraduationYear FROM dbo.Graduates WHERE StudentId=@sid))", tx, ("@rec", draft.Recipient), ("@lang", draft.Template.Language), ("@n", number), ("@sid", draft.StudentId), ("@s", draft.StudentName), ("@t", draft.Template.Id), ("@tn", draft.Template.Name), ("@d", draft.Date), ("@u", user.Id), ("@j", snapshot), ("@b", rendered), ("@di", draft.DepartmentId), ("@dn", draft.DepartmentName), ("@ty", draft.Template.TypeId), ("@tyn", draft.Template.TypeName), ("@v", draft.Template.Version));
            int id = Convert.ToInt32(insert.ExecuteScalar());
            Db.Audit(c, tx, user.Id, "Issue document", number);
            results.Add(new(id, number, rendered));
            if(requestId is int rid){
                using var finish=Db.Command(c,"UPDATE dbo.DocumentRequests SET Status='Issued',IssuedId=@doc,ChangedBy=@u,UpdatedAt=SYSUTCDATETIME(),Reason=NULL,Payload=@p,PersonName=@name WHERE Id=@i AND Revision=@r AND ((@direct=0 AND Status='Reviewed') OR (@direct=1 AND CreatedBy=@u AND Status IN ('Draft','Preparing','Returned')))",tx,("@doc",id),("@u",user.Id),("@i",rid),("@r",requestRev),("@direct",resumeDirect),("@p",JsonSerializer.Serialize(draft)),("@name",draft.StudentName));
                if(finish.ExecuteNonQuery()!=1)throw new InvalidOperationException("تغيرت المعاملة.");
                RequestWorkflow.Event(c,tx,user.Id,rid,"Issued",number);
            }
        }
        tx.Commit();
        return results;
    }
}
