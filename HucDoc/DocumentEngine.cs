using System.Data;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using A = DocumentFormat.OpenXml.Drawing;
using DW = DocumentFormat.OpenXml.Drawing.Wordprocessing;
using PIC = DocumentFormat.OpenXml.Drawing.Pictures;

namespace HucDoc;

public static partial class Documents
{
    static readonly Regex OldMarkerPattern = new(@"\{\{([\p{L}\p{N}_][\p{L}\p{N}_.-]{0,119})\}\}", RegexOptions.Compiled);
    public static readonly string[] CourseTokens = { "COURSE_YEAR", "COURSE_STAGE", "COURSE_SEMESTER", "COURSE_CODE", "COURSE_NAME_AR", "COURSE_NAME_EN", "COURSE_CREDITS", "COURSE_SCORE", "COURSE_GRADE_AR", "COURSE_GRADE_EN", "COURSE_ROUND", "COURSE_STATUS", "COURSE_REMARKS" };
    public static bool CourseToken(string name) => CourseTokens.Contains(name.Split('.')[0], StringComparer.OrdinalIgnoreCase);
    static IEnumerable<(OpenXmlPart Part, OpenXmlElement Root)> Parts(WordprocessingDocument doc)
    {
        var main = doc.MainDocumentPart ?? throw new InvalidDataException("الملف ليس قالب Word صالحاً.");
        yield return (main, main.Document);
        foreach (var h in main.HeaderParts)
            if (h.Header != null)
                yield return (h, h.Header);
        foreach (var f in main.FooterParts)
            if (f.Footer != null)
                yield return (f, f.Footer);
        if (main.FootnotesPart?.Footnotes is { } notes)
            yield return (main.FootnotesPart, notes);
        if (main.EndnotesPart?.Endnotes is { } endnotes)
            yield return (main.EndnotesPart, endnotes);
    }
    static IEnumerable<OpenXmlElement> Roots(WordprocessingDocument d) => Parts(d).Select(x => x.Root);
    static List<Text> ParagraphTexts(Paragraph p) => p.Descendants<Text>().Where(t => ReferenceEquals(t.Ancestors<Paragraph>().FirstOrDefault(), p)).ToList();
    static string Joined(Paragraph p) => string.Concat(ParagraphTexts(p).Select(t => t.Text));
    public static string[] Detect(byte[] bytes) => InspectBindings(bytes).Keys.ToArray();
    public static byte[] Render(byte[] template, Dictionary<string, string> values, List<Dictionary<string, string>> courses, IReadOnlyDictionary<string, byte[]>? images = null, IReadOnlyDictionary<string,string>? imageSizes=null,bool draftPreview=false)
    {
        if(ExcelTemplateEngine.IsExcel(template))return ExcelTemplateEngine.Render(template,values,courses,images,draftPreview);
        using var ms = new MemoryStream();
        ms.Write(template);
        ms.Position = 0;
        using (var doc = WordprocessingDocument.Open(ms, true))
        {
            if (!Roots(doc).Any(root => NativeControls(root).Count > 0))
                throw new InvalidOperationException("اربط حقول القالب في Word قبل الإصدار.");
            uint imageId = Roots(doc).SelectMany(r => r.Descendants<DW.DocProperties>()).Select(x => x.Id?.Value ?? 0).DefaultIfEmpty(0u).Max();
            uint NextId() => ++imageId;
            foreach (var (part, root) in Parts(doc))
            {
                if (ContainsOldMarkers(root))
                    throw new InvalidOperationException("القالب يحتوي نصوصاً من آلية الربط السابقة. افتح قالب Word واربط النصوص مباشرة قبل الإصدار.");
                var controls = NativeControls(root);
                var repeating = controls.Where(x => CourseToken(x.Key)).Select(x => x.Control.Ancestors<TableRow>().FirstOrDefault() ?? throw new InvalidDataException("حقل مادة دراسية خارج صف جدول.")).Distinct().ToList();
                if (!draftPreview && courses.Count == 0 && repeating.Count > 0)
                    throw new InvalidOperationException("هذا القالب يحتوي صفوف درجات، أضف درجات الطالب أولاً.");
                foreach (var row in repeating)
                {
                    if (row.Parent == null)
                        throw new InvalidDataException("صف درجات متداخل.");
                    var columns = NativeControls(row).Select(x => x.Key).Where(CourseToken).ToArray();
                    var filters = columns.Where(k => k.Contains('.')).Select(k => k.Substring(k.IndexOf('.') + 1)).Distinct().ToArray();
                    if (filters.Length > 1)
                        throw new InvalidOperationException("تعارض تحديد المرحلة أو الفصل ضمن صف واحد.");
                    var filter = filters.SingleOrDefault()?.Split('.') ?? new[] { "", "" };
                    if (filter.Length != 2)
                        throw new InvalidOperationException("أعد ربط صف المواد في القالب.");
                    bool Match(string expected, string? value) => expected == "" || string.Equals(expected, value?.Trim(), StringComparison.OrdinalIgnoreCase);
                    var selected = courses.Where(c => Match(filter[0], c.GetValueOrDefault("COURSE_STAGE")) && Match(filter[1], c.GetValueOrDefault("COURSE_SEMESTER"))).ToList();
                    if (selected.Count == 0 && !draftPreview)
                        throw new InvalidOperationException($"لا توجد مواد للمرحلة {filter[0]} والفصل {filter[1]}. راجع تسميات الخطة.");
                    if(selected.Count==0 && draftPreview)selected.Add(CourseTokens.ToDictionary(k=>k,k=>"",StringComparer.OrdinalIgnoreCase));
                    foreach (var course in selected)
                    {
                        var combined = new Dictionary<string, string>(values, StringComparer.OrdinalIgnoreCase);
                        foreach (var key in columns)
                            combined[key] = draftPreview?course.GetValueOrDefault(key.Split('.')[0])??"":course[key.Split('.')[0]];
                        var clone = (TableRow)row.CloneNode(true);
                        FillNative(clone, combined, part, images, NextId, imageSizes,draftPreview);
                        row.InsertBeforeSelf(clone);
                    }
                    row.Remove();
                }
                FillNative(root, values, part, images, NextId, imageSizes,draftPreview);
            }

        }
        return ms.ToArray();
    }
    static Drawing MakeDrawing(OpenXmlPart owner, byte[] bytes, uint id, string? size=null)
    {
        string mime = ImageValue.Validate(bytes);
        var image = owner.AddNewPart<ImagePart>(contentType: mime, id: null);
        using (var input = new MemoryStream(bytes))
            image.FeedData(input);
        string rel = owner.GetIdOfPart(image);
        long cx = 1500000, cy = 800000;
        if(!string.IsNullOrWhiteSpace(size)){
            var parts=size.Split('x','X','×');
            if(parts.Length!=2 || !double.TryParse(parts[0],System.Globalization.NumberStyles.Number,System.Globalization.CultureInfo.InvariantCulture,out var mmW) || !double.TryParse(parts[1],System.Globalization.NumberStyles.Number,System.Globalization.CultureInfo.InvariantCulture,out var mmH) || mmW<5||mmW>190||mmH<5||mmH>270) throw new ArgumentException("أبعاد الصورة بالملم مثل 35x45");
            cx=(long)(mmW*36000);cy=(long)(mmH*36000);
        }
        using (var stream = new MemoryStream(bytes))
        {
            var bitmap = System.Windows.Media.Imaging.BitmapDecoder.Create(stream, System.Windows.Media.Imaging.BitmapCreateOptions.PreservePixelFormat, System.Windows.Media.Imaging.BitmapCacheOption.OnLoad).Frames[0];
            double ratio = Math.Min(cx / (double)bitmap.PixelWidth, cy / (double)bitmap.PixelHeight);
            cx = (long)(bitmap.PixelWidth * ratio);
            cy = (long)(bitmap.PixelHeight * ratio);
        }
        var picture = new PIC.Picture(new PIC.NonVisualPictureProperties(new PIC.NonVisualDrawingProperties { Id = id, Name = "FieldImage" + id }, new PIC.NonVisualPictureDrawingProperties()), new PIC.BlipFill(new A.Blip { Embed = rel }, new A.Stretch(new A.FillRectangle())), new PIC.ShapeProperties(new A.Transform2D(new A.Offset { X = 0, Y = 0 }, new A.Extents { Cx = cx, Cy = cy }), new A.PresetGeometry(new A.AdjustValueList()) { Preset = A.ShapeTypeValues.Rectangle }));
        return new Drawing(new DW.Inline(new DW.Extent { Cx = cx, Cy = cy }, new DW.EffectExtent { LeftEdge = 0, TopEdge = 0, RightEdge = 0, BottomEdge = 0 }, new DW.DocProperties { Id = id, Name = "FieldImage" + id }, new DW.NonVisualGraphicFrameDrawingProperties(new A.GraphicFrameLocks { NoChangeAspect = true }), new A.Graphic(new A.GraphicData(picture) { Uri = "http://schemas.openxmlformats.org/drawingml/2006/picture" })) { DistanceFromTop = 0, DistanceFromBottom = 0, DistanceFromLeft = 0, DistanceFromRight = 0 });
    }
    public static List<Dictionary<string, string>> Plan(Db db, int sid)
    {
        var list = new List<Dictionary<string, string>>();
        foreach (DataRow r in db.Query("SELECT p.* FROM dbo.Subjects p JOIN dbo.Students s ON p.DepartmentId=s.DepartmentId WHERE s.Id=@i ORDER BY p.SortOrder,p.Id", ("@i", sid)).Rows)
        {
            var row = CourseTokens.ToDictionary(k => k, k => "", StringComparer.OrdinalIgnoreCase);
            foreach (var (i, col) in new[] { (1, "Stage"), (2, "Semester"), (3, "CourseCode"), (4, "NameAr"), (5, "NameEn"), (6, "Credits") })
                row[CourseTokens[i]] = Db.Str(r[col]);
            list.Add(row);
        }
        return list;
    }
    public static List<Dictionary<string, string>> Courses(Db db, int? studentId)
    {
        var list = new List<Dictionary<string, string>>();
        if (studentId == null)
            return list;
        foreach (DataRow r in db.Query("SELECT * FROM dbo.Courses WHERE StudentId=@i ORDER BY SortOrder,Id", ("@i", studentId)).Rows)
        {
            var m = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var cols = new[] { "AcademicYear", "Stage", "Semester", "CourseCode", "NameAr", "NameEn", "Credits", "Score", "GradeAr", "GradeEn", "RoundName", "CourseStatus", "Remarks" };
            for (int i = 0; i < cols.Length; i++)
                m[CourseTokens[i]] = Db.Str(r[cols[i]]);
            list.Add(m);
        }
        return list;
    }
    public static Dictionary<string, string> Sources(Db db, int? studentId, int? signerId, DateTime date, int? signer2Id = null, int? signer3Id = null)
    {
        var m = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (studentId != null)
        {
            var t = db.Query(@"SELECT s.*,d.NameAr DepartmentAr,d.NameEn DepartmentEn,d.CollegeAr,d.CollegeEn,d.DegreeAr,d.DegreeEn,d.SpecialtyAr,d.SpecialtyEn,p.NameAr ProvinceAr,p.NameEn ProvinceEn,
    COALESCE(g.NameAr,ga.NameAr) GradeAr,COALESCE(g.NameEn,ga.NameEn) GradeEn,
    COALESCE(st.NameAr,s.StudyTypeAr) ActualStudyAr,COALESCE(st.NameEn,s.StudyTypeEn) ActualStudyEn,er.NameAr ExamRoundAr,er.NameEn ExamRoundEn,
    COALESCE(ac.NameAr,s.AdmissionChannelAr) ActualAdmissionAr,COALESCE(ac.NameEn,s.AdmissionChannelEn) ActualAdmissionEn,
    COALESCE(sb.NameAr,s.SchoolBranchAr) ActualBranchAr,COALESCE(sb.NameEn,s.SchoolBranchEn) ActualBranchEn,ss.NameAr StudentStateAr,ss.NameEn StudentStateEn
    FROM dbo.Students s LEFT JOIN dbo.Departments d ON d.Id=s.DepartmentId LEFT JOIN dbo.Provinces p ON p.Id=s.ProvinceId
    LEFT JOIN dbo.GradeScales g ON g.Id=s.GradeScaleId
    LEFT JOIN dbo.ReferenceValues st ON st.Id=s.StudyTypeId LEFT JOIN dbo.ReferenceValues er ON er.Id=s.ExamRoundId
    LEFT JOIN dbo.ReferenceValues ac ON ac.Id=s.AdmissionChannelId LEFT JOIN dbo.ReferenceValues sb ON sb.Id=s.SchoolBranchId LEFT JOIN dbo.ReferenceValues ss ON ss.Id=s.StatusId
    OUTER APPLY (SELECT TOP(1) NameAr,NameEn FROM dbo.GradeScales WHERE Active=1 AND s.GPA BETWEEN MinScore AND MaxScore ORDER BY MinScore DESC) ga
    WHERE s.Id=@i", ("@i", studentId));
            if (t.Rows.Count == 1)
                foreach (DataColumn c in t.Columns)
                {
                    var value = t.Rows[0][c];
                    m["student." + c.ColumnName] = value is DateTime d ? d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : Db.Str(value);
                }
        }
        if (studentId != null)
        {
            var graduate = db.Query(@"SELECT g.NameAr,g.NameEn,g.BirthAr,g.BirthEn,g.AdmissionYear,g.GraduationYear,g.GPA,g.FirstGPA,g.RankNo,g.GraduateCount,o.OrderNo,o.OrderDate,
   st.NameAr ActualStudyAr,st.NameEn ActualStudyEn,er.NameAr ExamRoundAr,er.NameEn ExamRoundEn,gr.NameAr GradeAr,gr.NameEn GradeEn
   FROM dbo.Graduates g LEFT JOIN dbo.UniversityOrders o ON o.Id=g.OrderId JOIN dbo.ReferenceValues st ON st.Id=g.StudyTypeId JOIN dbo.ReferenceValues er ON er.Id=g.ExamRoundId
   OUTER APPLY(SELECT TOP 1 NameAr,NameEn FROM dbo.GradeScales WHERE Active=1 AND ROUND(g.GPA,2) BETWEEN MinScore AND MaxScore ORDER BY MinScore DESC)gr WHERE g.StudentId=@i", ("@i", studentId));
            if (graduate.Rows.Count == 1)
                foreach (DataColumn col in graduate.Columns)
                {
                    var v = graduate.Rows[0][col];
                    m["student." + col.ColumnName] = v switch
                    {
                        DateTime dateValue => dateValue.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                        decimal x => x.ToString("0.######", CultureInfo.InvariantCulture),
                        _ => Db.Str(v)
                    };
                    m["graduate."+col.ColumnName]=m["student."+col.ColumnName];
                }
            foreach (DataRow order in db.Query(@"SELECT v.Code,o.OrderNo,o.OrderDate,o.Subject FROM dbo.OrderStudents os JOIN dbo.UniversityOrders o ON os.OrderId=o.Id JOIN dbo.ReferenceValues v ON v.Id=o.TypeId WHERE os.StudentId=@i ORDER BY o.OrderDate,o.Id", ("@i", studentId)).Rows)
            {
                var key = "order." + Db.Str(order["Code"]) + ".";
                m[key + "No"] = Db.Str(order["OrderNo"]);
                m[key + "Date"] = ((DateTime)order["OrderDate"]).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                m[key + "Subject"] = Db.Str(order["Subject"]);
            }
        }
        foreach (var (oldKey, newKey) in new[] { ("StudyTypeAr", "ActualStudyAr"), ("StudyTypeEn", "ActualStudyEn"), ("AdmissionChannelAr", "ActualAdmissionAr"), ("AdmissionChannelEn", "ActualAdmissionEn"), ("SchoolBranchAr", "ActualBranchAr"), ("SchoolBranchEn", "ActualBranchEn") })
            m["student." + oldKey] = m.GetValueOrDefault("student." + newKey) ?? "";
        var signerIds = new[]{signerId, signer2Id, signer3Id};
        for(int slot=0;slot<signerIds.Length;slot++)
            SignerDirectory.Apply(m,slot,SignerDirectory.Get(db,signerIds[slot],date));
        foreach (DataRow r in db.Query("SELECT KeyName,ValueText FROM dbo.Settings WHERE KeyName<>N'AppLogoBase64'").Rows)
            m["setting." + Db.Str(r["KeyName"])] = Db.Str(r["ValueText"]);
        m["student.GenderAr"] = m.GetValueOrDefault("student.Gender") switch
        {
            "Male" => "ذكر",
            "Female" => "أنثى",
            _ => ""
        };
        m["student.GenderEn"] = m.GetValueOrDefault("student.Gender") ?? "";
        m["system.IssueDate"] = date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        m["system.DocumentNo"] = "";
        return m;
    }
    public static List<Choice> SourceChoices()
    {
        var list = new List<Choice> { new("manual", "إدخال يدوي"), new("constant", "قيمة ثابتة قابلة للتعديل"), new("gender", "صياغة حسب الجنس"), new(DocumentPolicy.ManualSignature, "مكان التوقيع اليدوي (فارغ)"), new("signature.date.manual", "تاريخ التوقيع — يكتب يدوياً"), new("system.DocumentNo", "عدد الوثيقة"), new("system.IssueDate", "تاريخ الإصدار") };
        foreach (var (key, label) in new[] { ("BirthAr", "سنة التولد والمحافظة عربي"), ("BirthEn", "سنة التولد والمحافظة English"), ("GraduationYear", "سنة التخرج"), ("GPA", "معدل الخريج"), ("FirstGPA", "معدل الأول على الدفعة"), ("RankNo", "تسلسل الخريج"), ("GraduateCount", "مجموع خريجي الدفعة"), ("OrderNo", "الأمر الجامعي للتخرج"), ("OrderDate", "تاريخ الأمر الجامعي"), ("Photo", "الصورة الشخصية"), ("SpecialtyAr", "التخصص عربي"), ("SpecialtyEn", "التخصص English") })
            list.Add(new Choice("student." + key, "الخريج • " + label));
        list.Add(new("student.NameAr","اسم الطالب / اسم الخريج بالعربية"));
        list.Add(new("student.NameEn","اسم الطالب / اسم الخريج بالإنجليزية"));
        list.Add(new("graduate.NameAr","اسم الخريج بالعربية (سجل الخريجين)"));
        list.Add(new("graduate.NameEn","اسم الخريج بالإنجليزية (سجل الخريجين)"));
        foreach (var f in Catalogs.Students.Fields.Where(f => f.Type != "lookup" && f.Type != "bool" && f.Name is not ("NameAr" or "NameEn")))
            list.Add(new("student." + f.Name, "الطالب: " + f.Label));
        foreach (var (key, label) in new[] { ("StudentStateAr","حالة الطالب عربي"), ("StudentStateEn","حالة الطالب إنجليزي"), ("GenderAr", "الجنس عربي"), ("GenderEn", "الجنس إنجليزي"), ("DepartmentAr", "القسم عربي"), ("DepartmentEn", "القسم إنجليزي"), ("CollegeAr", "الكلية عربي"), ("CollegeEn", "الكلية إنجليزي"), ("DegreeAr", "الشهادة عربي"), ("DegreeEn", "الشهادة إنجليزي"), ("ProvinceAr", "المحافظة عربي"), ("ProvinceEn", "المحافظة إنجليزي"), ("GradeAr", "التقدير عربي"), ("GradeEn", "التقدير إنجليزي") })
            list.Add(new("student." + key, label));
        foreach (var (k, l) in new[] { ("StudyTypeAr", "نوع الدراسة عربي"), ("StudyTypeEn", "نوع الدراسة English"), ("ExamRoundAr", "الدور عربي"), ("ExamRoundEn", "الدور English"), ("AdmissionChannelAr", "قناة القبول عربي"), ("AdmissionChannelEn", "قناة القبول English"), ("SchoolBranchAr", "فرع الإعدادية عربي"), ("SchoolBranchEn", "فرع الإعدادية English") })
            list.Add(new("student." + k, l));
        foreach (var (prefix, number) in new[] { ("signer.", "1"), ("signer2.", "2"), ("signer3.", "3") })
            foreach (var (key, label) in new[] { ("NameAndTitleAr", "مسؤول: الاسم والمنصب عربي"), ("NameAndTitleEn", "مسؤول: الاسم والمنصب English"), ("NameAr", "اسم الموقع عربي"), ("NameEn", "اسم الموقع إنجليزي"), ("TitleAr", "منصب الموقع عربي"), ("TitleEn", "منصب الموقع إنجليزي"), ("AcademicTitleAr", "اللقب العلمي عربي"), ("AcademicTitleEn", "اللقب العلمي إنجليزي") })
                list.Add(new(prefix + key, label + " " + number));
        foreach (var key in new[] { "InstitutionAr", "InstitutionEn", "AddressAr", "AddressEn" })
            list.Add(new("setting." + key, key switch
            {
                "InstitutionAr" => "اسم المؤسسة بالعربية",
                "InstitutionEn" => "اسم المؤسسة بالإنجليزية",
                "AddressAr" => "عنوان المؤسسة بالعربية",
                _ => "عنوان المؤسسة بالإنجليزية"
            }));
        return list;
    }
    public static List<Choice> AllSources(Db db)
    {
        var list = SourceChoices();
        foreach (DataRow f in db.Query("SELECT Id,NameAr FROM dbo.GeneralFields WHERE Active=1").Rows)
            foreach (var l in new[] { "Ar", "En" })
                list.Add(new Choice("global." + f["Id"] + "." + l, Db.Str(f["NameAr"]) + " • " + l));
        foreach (DataRow f in db.Query("SELECT DISTINCT Slot FROM dbo.Auditors WHERE Active=1").Rows)
            foreach (var l in new[] { "Ar", "En" })
                list.Add(new Choice("auditor." + f["Slot"] + "." + l, "المدقق " + f["Slot"] + " • " + l));
        foreach (DataRow r in db.Query("SELECT v.NameAr,v.Code FROM dbo.ReferenceValues v JOIN dbo.ReferenceTables t ON v.TableId=t.Id WHERE t.Code='OrderTypes' AND v.Active=1").Rows)
            foreach (var (key, label) in new[] { ("No", "العدد"), ("Date", "التاريخ"), ("Subject", "الموضوع") })
                list.Add(new Choice("order." + r["Code"] + "." + key, "آخر أمر " + r["NameAr"] + " • " + label));
        return list;
    }
    public static string Guess(string token)
    {
        var aliases = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["STUDENT_NAME_AR"] = "student.NameAr",
            ["STUDENT_NAME_EN"] = "student.NameEn",
            ["STUDENT_NO"] = "student.StudentNo",
            ["DEPARTMENT_AR"] = "student.DepartmentAr",
            ["DEPARTMENT_EN"] = "student.DepartmentEn",
            ["COLLEGE_AR"] = "student.CollegeAr",
            ["COLLEGE_EN"] = "student.CollegeEn",
            ["DEGREE_AR"] = "student.DegreeAr",
            ["DEGREE_EN"] = "student.DegreeEn",
            ["PROVINCE_AR"] = "student.ProvinceAr",
            ["PROVINCE_EN"] = "student.ProvinceEn",
            ["GRADE_AR"] = "student.GradeAr",
            ["GRADE_EN"] = "student.GradeEn",
            ["GPA"] = "student.GPA",
            ["RANK"] = "student.RankNo",
            ["GRADUATE_COUNT"] = "student.GraduateCount",
            ["GRADUATION_YEAR"] = "student.GraduationYear",
            ["ADMISSION_YEAR"] = "student.AdmissionYear",
            ["DOCUMENT_NO"] = "system.DocumentNo",
            ["ISSUE_DATE"] = "system.IssueDate",
            ["SIGNER_AR"] = "signer.NameAr",
            ["SIGNER_EN"] = "signer.NameEn",
            ["SIGNER_TITLE_AR"] = "signer.TitleAr",
            ["SIGNER_TITLE_EN"] = "signer.TitleEn",
            ["INSTITUTION_AR"] = "setting.InstitutionAr",
            ["INSTITUTION_EN"] = "setting.InstitutionEn",
            ["GENDER_PHRASE"] = "gender",
            ["GENDER_PRONOUN"] = "gender"
        };
        string Norm(string v) => Regex.Replace(v, "[^\\p{L}\\p{N}]", "").ToUpperInvariant();
        var canonical = Norm(token);
        if (aliases.TryGetValue(token, out var key))
            return key;
        var normalized = aliases.FirstOrDefault(x => Norm(x.Key) == canonical);
        if (normalized.Value != null)
            return normalized.Value;
        if (canonical == "DOCUMENTNUMBER")
            return "system.DocumentNo";
        return SourceChoices().Select(x => Db.Str(x.Value)).FirstOrDefault(x => Norm(x) == canonical || x.StartsWith("student.") && Norm(x[8..]) == canonical) ?? "manual";
    }
    public static void WordPrint(string docx)
    {
        if(Path.GetExtension(docx).Equals(".xlsx",StringComparison.OrdinalIgnoreCase)){ExcelOffice.Print(docx);return;}
        var type = Type.GetTypeFromProgID("Word.Application") ?? throw new InvalidOperationException("تتطلب الطباعة Microsoft Word.");
        dynamic? app = null;
        dynamic? doc = null;
        try
        {
            app = Activator.CreateInstance(type)!;
            app.Visible = false;
            app.DisplayAlerts = 0;
            doc = app.Documents.Open(docx, ReadOnly: true, AddToRecentFiles: false);
            app.Visible = true;
            doc.Activate();
            if ((int)app.Dialogs[88].Show() == 0)
                throw new OperationCanceledException("ألغيت الطباعة.");
            while ((int)app.BackgroundPrintingStatus > 0)
                System.Threading.Thread.Sleep(100);
        }
        finally { try { if (doc != null) { try { doc.Close(false); } finally { System.Runtime.InteropServices.Marshal.FinalReleaseComObject(doc); } } } finally { if (app != null) { try { app.Quit(false); } finally { System.Runtime.InteropServices.Marshal.FinalReleaseComObject(app); } } } }
    }
    public static void WordPdf(string docx, string pdf)
    {
        if(Path.GetExtension(docx).Equals(".xlsx",StringComparison.OrdinalIgnoreCase)){ExcelOffice.Export(docx,pdf,false);return;}
        var type = Type.GetTypeFromProgID("Word.Application") ?? throw new InvalidOperationException("يتطلب تصدير PDF تثبيت Microsoft Word على هذا الجهاز.");
        dynamic? app = null;
        dynamic? doc = null;
        try
        {
            app = Activator.CreateInstance(type)!;
            app.Visible = false;
            app.DisplayAlerts = 0;
            doc = app.Documents.Open(docx, ReadOnly: true, AddToRecentFiles: false);
            doc.ExportAsFixedFormat(pdf, 17);
        }
        finally { if (doc != null) { try { doc.Close(false); } finally { System.Runtime.InteropServices.Marshal.FinalReleaseComObject(doc); } } if (app != null) { try { app.Quit(false); } finally { System.Runtime.InteropServices.Marshal.FinalReleaseComObject(app); } } }
    }
}
