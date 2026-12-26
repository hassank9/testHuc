using System.Data;
using System.Globalization;
using System.Text.RegularExpressions;
namespace HucDoc;
public sealed record Definition(int Id, int? VariableId, string Token, string Label, string DataType, string Language, string SourceKey, string DefaultText, int? ReferenceTableId, int? GenderRuleId, string LinkedToken, string Expression, string Options, string MaleText, string FemaleText, bool Required, int SortOrder)
{
    public static Definition Read(DataRow r)
    {
        string S(string key, string fallback = "") => r.Table.Columns.Contains(key) ? Db.Str(r[key]) : fallback;
        int? I(string key) => r.Table.Columns.Contains(key) && r[key] != DBNull.Value ? Convert.ToInt32(r[key]) : null;
        return new(I("Id") ?? 0, I("VariableId"), S("Token"), S("Label"), S("DataType", "text"), S("Language", "bi"), S("SourceKey", "manual"), S("DefaultText"), I("ReferenceTableId"), I("GenderRuleId"), S("LinkedToken"), S("Expression"), S("Options"), S("MaleText"), S("FemaleText"), r.Table.Columns.Contains("Required") && Convert.ToBoolean(r["Required"]), I("SortOrder") ?? 0);
    }
    public static Definition New(string token, int order = 0)
    {
        string norm = Regex.Replace(token, "_", "").ToUpperInvariant();
        var source = norm switch
        {
            "STUDENTNAMEAR" => "student.NameAr",
            "STUDENTNAMEEN" => "student.NameEn",
            "GOVERNORATEAR" or "PROVINCEAR" => "student.ProvinceAr",
            "GOVERNORATEEN" or "PROVINCEEN" => "student.ProvinceEn",
            "DOCUMENTNO" => "system.DocumentNo",
            "DOCUMENTDATE" or "ISSUEDATE" => "system.IssueDate",
            "RANK" => "student.RankNo",
            "GRADUATECOUNT" => "student.GraduateCount",
            "EXAMROUNDAR" => "student.ExamRoundAr",
            "EXAMROUNDEN" => "student.ExamRoundEn",
            "STUDYTYPEAR" => "student.StudyTypeAr",
            "STUDYTYPEEN" => "student.StudyTypeEn",
            "SIGNATURE" or "SIGNATURE1" or "SIGNATURE2" or "SIGNATURE3" => DocumentPolicy.ManualSignature,
            _ => Documents.Guess(token)
        };
        string type = source == "system.IssueDate" ? "date" : source is "student.GPA" or "student.RankNo" or "student.GraduateCount" ? "number" : "text";
        string lang = token.EndsWith("_AR", StringComparison.OrdinalIgnoreCase) ? "ar" : token.EndsWith("_EN", StringComparison.OrdinalIgnoreCase) ? "en" : "bi";
        string label = Documents.SourceChoices().FirstOrDefault(x => Equals(x.Value, source))?.Label ?? token;
        if (source == DocumentPolicy.ManualSignature) label="مكان التوقيع اليدوي";
        if (source == "manual")
            label = token;
        return new(0, null, token, label, type, lang, source, "", null, null, "", "", "", norm == "GENDERPHRASE" ? "الطالب" : norm == "GENDERPRONOUN" ? "هو" : "", norm == "GENDERPHRASE" ? "الطالبة" : norm == "GENDERPRONOUN" ? "هي" : "", source!=DocumentPolicy.ManualSignature, order);
    }
}
public static class DynamicVariables
{
    public static List<Definition> Load(Db db, int templateId) => db.Query("SELECT * FROM dbo.TemplateVariables WHERE TemplateId=@i ORDER BY SortOrder,Id", ("@i", templateId)).Rows.Cast<DataRow>().Select(r=>WithoutSignature(Definition.Read(r))).ToList();
    public static List<Definition> Library(Db db) => db.Query("SELECT * FROM dbo.Variables WHERE Active=1 ORDER BY Token").Rows.Cast<DataRow>().Select(r=>WithoutSignature(Definition.Read(r))).ToList();
    public static Definition WithoutSignature(Definition d)=>DocumentPolicy.HandSignature(d.SourceKey,d.Token) ? d with { SourceKey=DocumentPolicy.HandDate(d.SourceKey,d.Token)?"signature.date.manual":DocumentPolicy.ManualSignature,DataType="text",Required=false,DefaultText="",Label=DocumentPolicy.HandDate(d.SourceKey,d.Token)?"تاريخ التوقيع اليدوي (فارغ)":"مكان التوقيع اليدوي (فارغ)",LinkedToken="",Expression="",ReferenceTableId=null,GenderRuleId=null,Options="",MaleText="",FemaleText="" } : d;
    public static void Validate(Definition d)
    {
        if (!Regex.IsMatch(d.Token, @"^[\p{L}\p{N}_][\p{L}\p{N}_.-]{0,119}$"))
            throw new ArgumentException("رمز المتغير غير صالح.");
        if (string.IsNullOrWhiteSpace(d.Label) || d.Label.Length > 180)
            throw new ArgumentException("عنوان الحقل مطلوب ولا يتجاوز 180 محرفاً.");
        if(DocumentPolicy.HandSignature(d.SourceKey,d.Token))return;
        if (d.SourceKey == "linked" && d.LinkedToken.Trim() == "")
            throw new ArgumentException("حدد المتغير المرتبط.");
        if ((d.DataType is "calculated" or "conditional") && d.Expression.Trim() == "")
            throw new ArgumentException("أدخل صيغة الحساب أو الشرط.");
        if (d.DataType == "conditional" && (d.LinkedToken.Trim() == "" || d.Expression.Split('|').Length != 3))
            throw new ArgumentException("الشرط يحتاج متغيراً مرتبطاً وصيغة: قيمة|نعم|لا.");
        if ((d.DataType is "choice" or "multiple") && d.ReferenceTableId == null && d.Options.Trim() == "")
            throw new ArgumentException("أدخل الخيارات أو اختر جدولاً مرجعياً.");
        if (d.SourceKey == "gender" && d.GenderRuleId == null && d.MaleText.Trim() == "" && d.FemaleText.Trim() == "")
            throw new ArgumentException("اختر قاعدة لغوية أو اكتب صيغة المذكر والمؤنث.");
        if (SignerDirectory.Slot(d.SourceKey)>=0 && d.DataType!="text")
            throw new ArgumentException("مصدر مسؤول: اختر نوع نص للاسم والمنصب. التوقيع يدوياً.");
        if (d.DataType == "image" && d.SourceKey != "manual" && d.SourceKey != "student.Photo")
            throw new ArgumentException("مصدر الصورة إما إدخال يدوي أو صورة الطالب.");
    }
    public static string[] Options(Db db, Definition d)
    {
        if (d.ReferenceTableId == null)
            return d.Options.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Distinct().ToArray();
        var table = db.Query("SELECT v.NameAr,v.NameEn FROM dbo.ReferenceValues v JOIN dbo.ReferenceTables t ON t.Id=v.TableId WHERE v.TableId=@i AND v.Active=1 AND t.Active=1 ORDER BY v.SortOrder,v.NameAr", ("@i", d.ReferenceTableId));
        return table.Rows.Cast<DataRow>().Select(r => d.Language == "en" ? Db.Str(r["NameEn"]) : d.Language == "bi" ? Db.Str(r["NameAr"]) + " / " + Db.Str(r["NameEn"]) : Db.Str(r["NameAr"])).Distinct().ToArray();
    }
    public static string Initial(Db db, Definition d, Dictionary<string, string> sources)
    {
        if (DocumentPolicy.HandSignature(d.SourceKey,d.Token)) return "";
        if (d.SourceKey == "gender")
        {
            string g = sources.GetValueOrDefault("student.Gender") ?? "";
            if (d.GenderRuleId != null)
            {
                var t = db.Query("SELECT MaleText,FemaleText FROM dbo.GenderRules WHERE Id=@i AND Active=1", ("@i", d.GenderRuleId));
                if (t.Rows.Count > 0)
                    return g == "Male" ? Db.Str(t.Rows[0][0]) : g == "Female" ? Db.Str(t.Rows[0][1]) : d.DefaultText;
            }
            return g == "Male" ? d.MaleText : g == "Female" ? d.FemaleText : d.DefaultText;
        }
        if (d.SourceKey is "manual" or "constant" or "linked" || d.DataType is "calculated" or "conditional")
            return d.DefaultText;
        var value = sources.GetValueOrDefault(d.SourceKey);
        if(SignerDirectory.Slot(d.SourceKey)>=0) return value??"";
        return string.IsNullOrWhiteSpace(value) ? d.DefaultText : value;
    }
    public static void Evaluate(IReadOnlyList<Definition> definitions, Dictionary<string, string> values)
    {
        var map = definitions.ToDictionary(d => d.Token, StringComparer.OrdinalIgnoreCase);
        var pending = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var done = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        string Eval(string token)
        {
            if (!map.TryGetValue(token, out var d))
                throw new ArgumentException("المتغير المرتبط غير موجود: " + token);
            if (done.Contains(token))
                return values.GetValueOrDefault(token) ?? "";
            if (!pending.Add(token))
                throw new ArgumentException("تداخل دائري بين المتغيرات: " + token);
            if (d.DataType == "calculated")
                values[token] = Arithmetic.Calculate(d.Expression, k => Eval(k));
            else if (d.DataType == "conditional")
            {
                var parts = d.Expression.Split('|');
                if (parts.Length != 3)
                    throw new ArgumentException("صيغة شرط غير صالحة: " + token);
                values[token] = string.Equals(Eval(d.LinkedToken).Trim(), parts[0].Trim(), StringComparison.OrdinalIgnoreCase) ? parts[1] : parts[2];
            }
            else if (d.SourceKey == "linked")
                values[token] = Eval(d.LinkedToken);
            pending.Remove(token);
            done.Add(token);
            return values.GetValueOrDefault(token) ?? "";
        }
        foreach (var d in definitions)
            Eval(d.Token);
    }
    public static void Save(Db db, UserSession user, Definition d, int? templateId, int? globalId = null)
    {
        user.Require("Templates.Edit");
        d=WithoutSignature(d);
        Validate(d);
        using var c = db.Open();
        using var t = c.BeginTransaction();
        var a = new (string, object?)[] { ("@i", d.Id), ("@t", templateId), ("@v", d.VariableId), ("@k", d.Token), ("@l", d.Label), ("@dt", d.DataType), ("@la", d.Language), ("@s", d.SourceKey), ("@df", d.DefaultText), ("@r", d.ReferenceTableId), ("@g", d.GenderRuleId), ("@link", d.LinkedToken), ("@e", d.Expression), ("@o", d.Options), ("@m", d.MaleText), ("@f", d.FemaleText), ("@req", d.Required), ("@sort", d.SortOrder) };
        string sql = templateId.HasValue ? d.Id > 0 ? "UPDATE dbo.TemplateVariables SET VariableId=@v,Label=@l,DataType=@dt,Language=@la,SourceKey=@s,DefaultText=@df,ReferenceTableId=@r,GenderRuleId=@g,LinkedToken=@link,Expression=@e,Options=@o,MaleText=@m,FemaleText=@f,Required=@req,SortOrder=@sort WHERE Id=@i AND TemplateId=@t" : "INSERT dbo.TemplateVariables(TemplateId,VariableId,Token,Label,DataType,Language,SourceKey,DefaultText,ReferenceTableId,GenderRuleId,LinkedToken,Expression,Options,MaleText,FemaleText,Required,SortOrder) VALUES(@t,@v,@k,@l,@dt,@la,@s,@df,@r,@g,@link,@e,@o,@m,@f,@req,@sort)"
          : d.Id > 0 ? "UPDATE dbo.Variables SET Token=@k,Label=@l,DataType=@dt,Language=@la,SourceKey=@s,DefaultText=@df,ReferenceTableId=@r,GenderRuleId=@g,LinkedToken=@link,Expression=@e,Options=@o,Required=@req WHERE Id=@i" : "INSERT dbo.Variables(Token,Label,DataType,Language,SourceKey,DefaultText,ReferenceTableId,GenderRuleId,LinkedToken,Expression,Options,Required) VALUES(@k,@l,@dt,@la,@s,@df,@r,@g,@link,@e,@o,@req)";
        using var cmd = Db.Command(c, sql, t, a);
        cmd.ExecuteNonQuery();
        if (templateId != null)
        {
            using var bump = Db.Command(c, "UPDATE dbo.Templates SET VersionNo=VersionNo+1 WHERE Id=@i", t, ("@i", templateId));
            bump.ExecuteNonQuery();
        }
        if (templateId == null && d.Id > 0)
        {
            using (var rev = Db.Command(c, "UPDATE dbo.Templates SET VersionNo=VersionNo+1 WHERE Id IN(SELECT TemplateId FROM dbo.TemplateVariables WHERE VariableId=@i)", t, ("@i", d.Id)))
                rev.ExecuteNonQuery();
            using var sync = Db.Command(c, "UPDATE dbo.TemplateVariables SET Label=@l,DataType=@dt,Language=@la,SourceKey=@s,DefaultText=@df,ReferenceTableId=@r,GenderRuleId=@g,LinkedToken=@link,Expression=@e,Options=@o,Required=@req WHERE VariableId=@i", t, a);
            sync.ExecuteNonQuery();
        }
        Db.Audit(c, t, user.Id, "Save variable", d.Token);
        t.Commit();
    }
    // Used inside the import transaction, including definitions not yet configured.
    public static void InsertMapping(Microsoft.Data.SqlClient.SqlConnection c, Microsoft.Data.SqlClient.SqlTransaction t, int templateId, Definition d)
    {
        d=WithoutSignature(d);
        using var cmd = Db.Command(c, "INSERT dbo.TemplateVariables(TemplateId,VariableId,Token,Label,DataType,Language,SourceKey,DefaultText,ReferenceTableId,GenderRuleId,LinkedToken,Expression,Options,MaleText,FemaleText,Required,SortOrder) VALUES(@t,@v,@k,@l,@dt,@la,@s,@df,@r,@g,@link,@e,@o,@m,@f,@req,@sort)", t, ("@t", templateId), ("@v", d.VariableId), ("@k", d.Token), ("@l", d.Label), ("@dt", d.DataType), ("@la", d.Language), ("@s", d.SourceKey), ("@df", d.DefaultText), ("@r", d.ReferenceTableId), ("@g", d.GenderRuleId), ("@link", d.LinkedToken), ("@e", d.Expression), ("@o", d.Options), ("@m", d.MaleText), ("@f", d.FemaleText), ("@req", d.Required), ("@sort", d.SortOrder));
        cmd.ExecuteNonQuery();
    }
}
public static class Arithmetic
{
    public static string Calculate(string formula, Func<string, string> resolve)
    {
        formula = Regex.Replace(formula, @"\[([\p{L}\p{N}_.-]+)\]", m => { if (!decimal.TryParse(resolve(m.Groups[1].Value), NumberStyles.Number, CultureInfo.InvariantCulture, out var n)) throw new ArgumentException("قيمة حسابية غير رقمية: " + m.Groups[1].Value); return "(" + n.ToString(CultureInfo.InvariantCulture) + ")"; });
        int i = 0;
        void Skip()
        {
            while (i < formula.Length && char.IsWhiteSpace(formula[i]))
                i++;
        }
        bool Eat(char c)
        {
            Skip();
            if (i < formula.Length && formula[i] == c)
            {
                i++;
                return true;
            }
            return false;
        }
        decimal Atom()
        {
            if (Eat('+'))
                return Atom();
            if (Eat('-'))
                return -Atom();
            if (Eat('('))
            {
                var n = Sum();
                if (!Eat(')'))
                    throw new ArgumentException("قوس حسابي غير مغلق.");
                return n;
            }
            Skip();
            int start = i;
            while (i < formula.Length && (char.IsAsciiDigit(formula[i]) || formula[i] == '.'))
                i++;
            if (start == i || !decimal.TryParse(formula[start..i], NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var x))
                throw new ArgumentException("صيغة حسابية غير صالحة.");
            return x;
        }
        decimal Product()
        {
            var x = Atom();
            while (true)
            {
                if (Eat('*'))
                    x *= Atom();
                else if (Eat('/'))
                    x /= Atom();
                else
                    return x;
            }
        }
        decimal Sum()
        {
            var x = Product();
            while (true)
            {
                if (Eat('+'))
                    x += Product();
                else if (Eat('-'))
                    x -= Product();
                else
                    return x;
            }
        }
        var result = Sum();
        Skip();
        if (i != formula.Length)
            throw new ArgumentException("رموز غير مسموحة في الحساب.");
        return result.ToString("0.##", CultureInfo.InvariantCulture);
    }
}
