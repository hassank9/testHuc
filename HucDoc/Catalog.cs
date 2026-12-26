using System.Data;
using Microsoft.EntityFrameworkCore;
using HucDoc.Models;
using HucDoc.ViewModels;
using Microsoft.Win32;
using System.IO;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
namespace HucDoc;

public record Choice(object? Value, string Label);
public record Field(string Name, string Label, string Type = "text", bool Required = false, string? LookupSql = null, string? Default = null, bool Wide = false);
public record Catalog(string Table, string Title, Field[] Fields, (string Key, string Label)[] Columns, string Query);
public static class Catalogs
{
    public static Field F(string n, string l, string t = "text", bool required = false, string? lookup = null, string? def = null, bool wide = false) => new(n, l, t, required, lookup, def, wide);
    public static string RefLookup(string code) => "SELECT v.Id,v.NameAr Label FROM dbo.ReferenceValues v JOIN dbo.ReferenceTables t ON t.Id=v.TableId WHERE v.Active=1 AND t.Active=1 AND t.Code=N'" + code + "' ORDER BY v.SortOrder,v.NameAr";
    public static readonly Catalog Students = new("Students", "بيانات الطلبة", new[]{
  F("StudentNo","الرقم الجامعي"),F("NameAr","الاسم بالعربية",required:true),F("NameEn","الاسم بالإنجليزية","en"),
  F("Gender","الجنس","gender",true,def:"Male"),F("DepartmentId","القسم","lookup",lookup:"SELECT Id,NameAr Label FROM dbo.Departments WHERE Active=1 ORDER BY NameAr"),
  F("ProvinceId","محافظة السكن","lookup",lookup:"SELECT Id,NameAr Label FROM dbo.Provinces WHERE Active=1 ORDER BY NameAr"),
  F("Stage","المرحلة"),F("StudyTypeId","نوع الدراسة","lookup",lookup:RefLookup("StudyTypes")),
  F("AdmissionChannelId","قناة القبول","lookup",lookup:RefLookup("AdmissionChannels")),
  F("SchoolAverage","معدل الطالب","decimal"),F("SchoolBranchId","فرع الطالب","lookup",lookup:RefLookup("SchoolBranches")),
  F("SchoolGraduationYear","سنة التخرج من الإعدادية"),F("AdmissionYear","سنة القبول"),
  F("FailedYears","عدد سنوات الرسوب","int"),F("SchoolCertificate","وثيقة الإعدادية"),F("CertificateVerification","صحة صدور وثيقة الإعدادية"),
  F("MedicalExam","الفحص الطبي"),F("Training","التدريب الصيفي 1"),F("Training2","التدريب الصيفي 2"),
  F("Stage1","حالة المرحلة الأولى"),F("Stage2","حالة المرحلة الثانية"),F("Stage3","حالة المرحلة الثالثة"),F("Stage4","حالة المرحلة الرابعة"),F("Stage5","حالة المرحلة الخامسة"),
  F("StatusId","حالة الطالب","lookup",lookup:RefLookup("StudentStates").Replace(" ORDER BY"," AND v.Code<>'Graduate' ORDER BY")),
  F("Notes","ملاحظات 1","multiline",wide:true),F("Notes2","ملاحظات 2","multiline",wide:true),F("Active","نشط","bool",def:"true")
 }, new[] { ("StudentNo", "الرقم"), ("NameAr", "الاسم"), ("NameEn", "English"), ("Department", "القسم"), ("Stage", "المرحلة"), ("StudyType", "الدراسة"), ("StudentState", "حالة الطالب"), ("AdmissionYear", "القبول"), ("Active", "نشط") },
    "SELECT s.*,d.NameAr Department,p.NameAr Province,COALESCE(st.NameAr,s.StudyTypeAr) StudyType,ss.NameAr StudentState FROM dbo.Students s LEFT JOIN dbo.Departments d ON d.Id=s.DepartmentId LEFT JOIN dbo.Provinces p ON p.Id=s.ProvinceId LEFT JOIN dbo.ReferenceValues st ON st.Id=s.StudyTypeId LEFT JOIN dbo.ReferenceValues ss ON ss.Id=s.StatusId WHERE NOT EXISTS(SELECT 1 FROM dbo.Graduates g WHERE g.StudentId=s.Id) ORDER BY s.NameAr");
    public static readonly Catalog Departments = new("Departments", "الأقسام", new[] { F("NameAr", "اسم القسم بالعربية", required: true), F("NameEn", "اسم القسم بالإنجليزية", "en", true), F("Code", "الرمز", "en"), F("CollegeAr", "الكلية بالعربية"), F("CollegeEn", "الكلية بالإنجليزية", "en"), F("DegreeAr", "اسم الشهادة بالعربية"), F("DegreeEn", "اسم الشهادة بالإنجليزية", "en"), F("SpecialtyAr", "التخصص عربي", "text"), F("SpecialtyEn", "التخصص English", "text"), F("StudySystem", "نظام الدراسة", "text"), F("Stages", "عدد المراحل", "int"), F("Terms", "عدد الفصول", "int"), F("StudyOptions", "أنواع الدراسة", "text"), F("Requirements", "متطلبات التخرج", "text"), F("TrainingRules", "التدريب الصيفي", "text"), F("WeightRules", "أوزان المراحل بالترتيب مثل 10,20,30,40", "text"), F("Active", "نشط", "bool", def: "true") }, new[] { ("NameAr", "اسم القسم"), ("NameEn", "English"), ("Code", "الرمز"), ("DegreeAr", "الشهادة"), ("Active", "نشط") }, "SELECT * FROM dbo.Departments ORDER BY NameAr");
    public static readonly Catalog Provinces = new("Provinces", "المحافظات", new[] { F("NameAr", "المحافظة بالعربية", required: true), F("NameEn", "المحافظة بالإنجليزية", "en", true), F("Active", "نشطة", "bool", def: "true") }, new[] { ("NameAr", "المحافظة"), ("NameEn", "English"), ("Active", "نشطة") }, "SELECT * FROM dbo.Provinces ORDER BY NameAr");
    public static readonly Catalog GradeScales = new("GradeScales", "سلم التقديرات", new[] { F("NameAr", "التقدير بالعربية", required: true), F("NameEn", "التقدير بالإنجليزية", "en", true), F("MinScore", "الحد الأدنى", "decimal", true), F("MaxScore", "الحد الأعلى", "decimal", true), F("Active", "نشط", "bool", def: "true") }, new[] { ("NameAr", "التقدير"), ("NameEn", "English"), ("MinScore", "من"), ("MaxScore", "إلى"), ("Active", "نشط") }, "SELECT * FROM dbo.GradeScales ORDER BY MinScore DESC");
    public static readonly Catalog Signatories = new("Signatories", "الموقعون", new[] { F("NameAr", "الاسم بالعربية", required: true), F("NameEn", "الاسم بالإنجليزية", "en"), F("PositionId", "المنصب الإداري", "lookup", lookup: RefLookup("Positions")), F("AcademicTitleId", "اللقب العلمي", "lookup", lookup: RefLookup("AcademicTitles")), F("TitleAr", "منصب إضافي عربي"), F("TitleEn", "منصب إضافي إنجليزي", "en"), F("EffectiveFrom", "بداية التكليف", "date"), F("EffectiveTo", "نهاية التكليف", "date"), F("Active", "نشط", "bool", def: "true") }, new[] { ("NameAr", "الاسم"), ("NameEn", "English"), ("Position", "المنصب"), ("AcademicTitle", "اللقب"), ("EffectiveFrom", "من"), ("EffectiveTo", "إلى"), ("Active", "نشط") }, "SELECT s.*,COALESCE(p.NameAr,s.TitleAr) Position,a.NameAr AcademicTitle FROM dbo.Signatories s LEFT JOIN dbo.ReferenceValues p ON p.Id=s.PositionId LEFT JOIN dbo.ReferenceValues a ON a.Id=s.AcademicTitleId ORDER BY s.NameAr");
    public static readonly Catalog ReferenceTables = new("ReferenceTables", "تعريف الجداول المرجعية", new[] { F("Code", "الرمز الداخلي", "en", true), F("NameAr", "الاسم بالعربية", required: true), F("NameEn", "الاسم بالإنجليزية", "en", true), F("Active", "نشط", "bool", def: "true") }, new[] { ("Code", "الرمز"), ("NameAr", "الجدول"), ("NameEn", "English"), ("Active", "نشط") }, "SELECT * FROM dbo.ReferenceTables ORDER BY NameAr");
    public static Catalog ReferenceValues(int tableId, string name) => new("ReferenceValues", name, new[] { F("Code", "الرمز", "en", true), F("NameAr", "القيمة بالعربية", required: true), F("NameEn", "القيمة بالإنجليزية", "en", true), F("SortOrder", "الترتيب", "int", true, def: "0"), F("Active", "نشط", "bool", def: "true") }, new[] { ("Code", "الرمز"), ("NameAr", "العربية"), ("NameEn", "English"), ("SortOrder", "الترتيب"), ("Active", "نشط") }, "SELECT * FROM dbo.ReferenceValues WHERE TableId=" + tableId.ToString(CultureInfo.InvariantCulture) + " ORDER BY SortOrder,NameAr");
    public static readonly Catalog DocumentTypes = new("DocumentTypes", "أنواع الوثائق", new[] { F("Code", "الرمز", "en", true), F("NameAr", "الاسم بالعربية", required: true), F("NameEn", "الاسم بالإنجليزية", "en", true), F("RequireReview", "يحتاج تدقيقاً واعتماداً قبل الإصدار", "bool"), F("Active", "نشط", "bool", def: "true") }, new[] { ("Code", "الرمز"), ("NameAr", "العربية"), ("NameEn", "English"), ("RequireReview", "يتطلب تدقيقاً"), ("Active", "نشط") }, "SELECT * FROM dbo.DocumentTypes ORDER BY NameAr");
    public static readonly Catalog GenderRules = new("GenderRules", "قواعد الصياغة اللغوية", new[] { F("Code", "الرمز", "en", true), F("Label", "العنوان", required: true), F("MaleText", "المذكر", required: true), F("FemaleText", "المؤنث", required: true), F("Language", "اللغة", "language", true, def: "ar"), F("Active", "نشطة", "bool", def: "true") }, new[] { ("Code", "الرمز"), ("Label", "العنوان"), ("MaleText", "المذكر"), ("FemaleText", "المؤنث"), ("Language", "اللغة"), ("Active", "نشطة") }, "SELECT * FROM dbo.GenderRules ORDER BY Label");
    public static readonly Catalog GeneralFields = new("GeneralFields", "القيم العامة", new[] { F("NameAr", "عنوان الحقل", required: true), F("ValueAr", "القيمة العربية"), F("ValueEn", "القيمة الإنجليزية", "en"), F("Active", "نشط", "bool", def: "true") }, new[] { ("NameAr", "الحقل"), ("ValueAr", "العربية"), ("ValueEn", "English"), ("Active", "نشط") }, "SELECT * FROM dbo.GeneralFields ORDER BY NameAr");
    public static readonly Catalog Auditors = new("Auditors", "تكليف المدققين", new[] { F("NameAr", "اسم المدقق", required: true), F("NameEn", "الاسم بالإنجليزية", "en"), F("DepartmentId", "القسم", "lookup", true, "SELECT Id,NameAr Label FROM dbo.Departments WHERE Active=1"), F("DocumentTypeId", "نوع الوثيقة", "lookup", true, "SELECT Id,NameAr Label FROM dbo.DocumentTypes WHERE Active=1"), F("Duty", "الدور", required: true), F("Slot", "ترتيب المدقق", "int", true, def: "1"), F("Active", "نشط", "bool", def: "true") }, new[] { ("NameAr", "المدقق"), ("Dept", "القسم"), ("Doc", "الوثيقة"), ("Duty", "الدور"), ("Slot", "الترتيب"), ("Active", "نشط") }, "SELECT a.*,d.NameAr Dept,t.NameAr Doc FROM dbo.Auditors a JOIN dbo.Departments d ON a.DepartmentId=d.Id JOIN dbo.DocumentTypes t ON t.Id=a.DocumentTypeId");
    public static Catalog Subjects(int dep) => new("Subjects", "خطة المواد", new[] { F("DepartmentId", "القسم", "lookup", true, "SELECT Id,NameAr Label FROM dbo.Departments WHERE Id=" + dep), F("Stage", "المرحلة"), F("Semester", "الفصل"), F("CourseCode", "رمز المادة"), F("NameAr", "اسم المادة", required: true), F("NameEn", "English", "en"), F("Credits", "الوحدات", "decimal"), F("SortOrder", "الترتيب", "int", true, def: "0") }, new[] { ("Stage", "المرحلة"), ("Semester", "الفصل"), ("CourseCode", "الرمز"), ("NameAr", "المادة"), ("NameEn", "English"), ("Credits", "الوحدات") }, "SELECT * FROM dbo.Subjects WHERE DepartmentId=" + dep + " ORDER BY SortOrder,Id");
    public static Catalog Courses(int studentId) => new("Courses", "درجات الطالب", new[] { F("AcademicYear", "السنة الدراسية"), F("Stage", "المرحلة"), F("Semester", "الفصل"), F("CourseCode", "رمز المادة", "en"), F("NameAr", "اسم المادة بالعربية", required: true), F("NameEn", "اسم المادة بالإنجليزية", "en"), F("Credits", "الوحدات", "decimal"), F("Score", "الدرجة", "decimal"), F("RoundName", "الدور"), F("CourseStatus", "حالة المادة"), F("Remarks", "الملاحظات والرموز"), F("GradeAr", "التقدير بالعربية"), F("GradeEn", "التقدير بالإنجليزية", "en"), F("SortOrder", "ترتيب العرض", "int", true, def: "0") }, new[] { ("AcademicYear", "السنة"), ("Stage", "المرحلة"), ("Semester", "الفصل"), ("NameAr", "المادة"), ("NameEn", "English"), ("Score", "الدرجة"), ("Credits", "الوحدات") }, "SELECT * FROM dbo.Courses WHERE StudentId=" + studentId.ToString(CultureInfo.InvariantCulture) + " ORDER BY SortOrder,Id");
}
public static class Forms
{
    public static Dictionary<string, object?>? Edit(Db db, Catalog catalog, Dictionary<string, object?>? existing, Action<Dictionary<string,object?>>? persist = null)
    {
        var w = Ui.Dialog(catalog.Title, 865, catalog.Fields.Length <= 6 ? 460 : 690);
        Grid NewGrid(){var g=new Grid{VerticalAlignment=VerticalAlignment.Top};g.ColumnDefinitions.Add(new ColumnDefinition());g.ColumnDefinitions.Add(new ColumnDefinition());return g;}
        var grid = NewGrid();
        var tabs = new TabControl { HorizontalContentAlignment=HorizontalAlignment.Stretch, VerticalContentAlignment=VerticalAlignment.Stretch };
        bool useTabs = catalog.Fields.Length > 8;
        var sections = new Dictionary<string, (Grid grid,int pos)>();
        var sectionTabs = new Dictionary<string,TabItem>();
        var fieldPanels = new Dictionary<string,FrameworkElement>();
        var fieldTabs = new Dictionary<string,TabItem>();
        // Reflow at narrow window widths, preserving the field order and wide fields.
        var layout = new Dictionary<Grid,List<(FrameworkElement Panel,bool Wide)>>();
        void Reflow(Grid target, bool narrow)
        {
            if (!layout.TryGetValue(target, out var items)) return;
            target.ColumnDefinitions.Clear();
            target.RowDefinitions.Clear();
            int cols=narrow?1:2;
            for(int i=0;i<cols;i++) target.ColumnDefinitions.Add(new ColumnDefinition());
            int index=0;
            foreach(var (panel,wide) in items)
            {
                if(wide && index%cols!=0) index+=cols-index%cols;
                int row=index/cols;
                while(target.RowDefinitions.Count<=row) target.RowDefinitions.Add(new RowDefinition { Height=GridLength.Auto });
                Grid.SetRow(panel,row); Grid.SetColumn(panel,index%cols); Grid.SetColumnSpan(panel,wide?cols:1);
                index+=wide?cols:1;
            }
        }
        string Section(Field f) => catalog.Table switch {
            "Students" => f.Name switch {
                "SchoolAverage" or "SchoolBranchId" or "SchoolGraduationYear" or "SchoolCertificate" or "CertificateVerification" or "MedicalExam" => "القبول والملف",
                "Training" or "Training2" or "Stage1" or "Stage2" or "Stage3" or "Stage4" or "Stage5" or "FailedYears" => "المراحل والتدريب",
                "Notes" or "Notes2" or "Active" => "الملاحظات",
                _ => "البيانات الأساسية"
            },
            "Graduates" => f.Name switch {
                "NameAr" or "NameEn" or "Gender" or "BirthAr" or "BirthEn" => "البيانات الشخصية",
                "OrderId" or "Photo" => "الأمر الجامعي والصورة",
                _ => "البيانات الأكاديمية"
            },
            "Departments" => f.Name switch {
                "StudySystem" or "Stages" or "Terms" or "StudyOptions" => "النظام الأكاديمي",
                "Requirements" or "TrainingRules" or "WeightRules" => "متطلبات التخرج",
                _ => "تعريف القسم"
            },
            "Signatories" => f.Name is "EffectiveFrom" or "EffectiveTo" or "Active" ? "التكليف" : "البيانات الأساسية",
            _ => Array.IndexOf(catalog.Fields,f)<8 ? "البيانات الأساسية" : "البيانات الإضافية"
        };
        var controls = new Dictionary<string, Func<object?>>();
        foreach (var f in catalog.Fields)
        {
            string section=Section(f);
            if(useTabs){
                if(!sections.TryGetValue(section,out var part)){
                    part=(NewGrid(),0);sections[section]=part;
                    var tab=new TabItem{Header=section,Content=Ui.Scroll(part.grid)};
                    sectionTabs[section]=tab;tabs.Items.Add(tab);
                }
                fieldTabs[f.Name]=sectionTabs[section];
                grid=part.grid;
            }
            var value = existing != null && existing.TryGetValue(f.Name, out var v) ? v : f.Default;
            var panel = new StackPanel { Margin = new Thickness(7, 1, 7, 3) };
            fieldPanels[f.Name]=panel;
            panel.Children.Add(Ui.Text(f.Label + (f.Required ? " *" : ""), 13, true));
            if (f.Type is "lookup" or "gender" or "language")
            {
                var choices = new List<Choice>();
                if (!f.Required || f.Type == "lookup")
                    choices.Add(new(null, "— غير محدد —"));
                if (f.Type == "gender")
                {
                    choices.Add(new("Male", "ذكر"));
                    choices.Add(new("Female", "أنثى"));
                }
                else if (f.Type == "language")
                {
                    choices.Add(new("ar", "العربية"));
                    choices.Add(new("en", "English"));
                    choices.Add(new("bi", "ثنائية اللغة"));
                }
                else
                {
                    foreach (DataRow r in db.Query(f.LookupSql!).Rows)
                        choices.Add(new(r["Id"], Db.Str(r["Label"])));
                    if (value != null && choices.All(x => !Equals(x.Value, value)))
                        choices.Add(new(value, "سجل غير نشط (" + Db.Str(value) + ")"));
                }
                var combo = new ComboBox { ItemsSource = choices, DisplayMemberPath = "Label", SelectedValuePath = "Value", SelectedValue = value };
                if (combo.SelectedIndex < 0)
                    combo.SelectedIndex = 0;
                panel.Children.Add(combo);
                controls[f.Name] = () => combo.SelectedValue;
            }
            else if (f.Type == "image")
            {
                byte[]? img = value as byte[];
                var status = Ui.Text(img == null ? "لا توجد صورة" : "صورة محفوظة");
                var thumb = new Image { Width = 180, Height = 64, Stretch = System.Windows.Media.Stretch.Uniform };
                void UpdateThumbnail()
                {
                    if (img == null)
                    {
                        thumb.Source = null;
                        return;
                    }
                    using var mem = new MemoryStream(img);
                    var bitmap = new System.Windows.Media.Imaging.BitmapImage();
                    bitmap.BeginInit();
                    bitmap.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
                    bitmap.StreamSource = mem;
                    bitmap.EndInit();
                    bitmap.Freeze();
                    thumb.Source = bitmap;
                }
                UpdateThumbnail();
                var bar = new WrapPanel();
                bar.Children.Add(Ui.Button("اختيار صورة", () => { var op = new OpenFileDialog { Filter = "Images|*.png;*.jpg;*.jpeg" }; if (op.ShowDialog() != true) return; img = File.ReadAllBytes(op.FileName); ImageValue.Validate(img); status.Text = Path.GetFileName(op.FileName); UpdateThumbnail(); }));
                bar.Children.Add(Ui.Button("مسح", () => { var file = Files5.Pick(true, true); if (file.HasValue) { img = file.Value.Bytes; UpdateThumbnail(); status.Text = file.Value.Name; } }));
                bar.Children.Add(Ui.Button("قص وتدوير",()=>{if(img==null)throw new ArgumentException("اختر الصورة.");var edited=PhotoEditor.Edit(img);if(edited!=null){img=edited;UpdateThumbnail();}}));
                bar.Children.Add(Ui.Button("إزالة", () => { img = null; status.Text = "لا توجد صورة"; UpdateThumbnail(); }));
                panel.Children.Add(bar);
                panel.Children.Add(status);
                panel.Children.Add(thumb);
                controls[f.Name] = () => img;
            }
            else if (f.Type == "date")
            {
                var dt = new DatePicker { SelectedDate = value is DateTime date ? date : null };
                panel.Children.Add(dt);
                controls[f.Name] = () => dt.SelectedDate;
            }
            else if (f.Type == "bool")
            {
                var chk = new CheckBox { Content = "نعم", IsChecked = value is bool b ? b : Db.Str(value) == "true", Margin = new Thickness(0, 8, 0, 16) };
                panel.Children.Add(chk);
                controls[f.Name] = () => chk.IsChecked == true;
            }
            else
            {
                var input = Ui.Input(Db.Str(value), f.Type is "en" or "decimal" or "int");
                input.MinWidth = 0;
                if (f.Type == "multiline")
                {
                    input.AcceptsReturn = true;
                    input.Height = 90;
                    input.TextWrapping = TextWrapping.Wrap;
                }
                panel.Children.Add(input);
                controls[f.Name] = () =>
                {
                    var s = input.Text.Trim();
                    if (s.Length == 0)
                        return null;
                    if (f.Type == "int")
                        return int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out var i) ? i : throw new ArgumentException("عدد غير صالح: " + f.Label);
                    if (f.Type == "decimal")
                    {
                        if (decimal.TryParse(s, NumberStyles.Number, CultureInfo.InvariantCulture, out var d) || decimal.TryParse(s, out d))
                            return d;
                        throw new ArgumentException("رقم غير صالح: " + f.Label);
                    }
                    return s;
                };
            }
            grid.Children.Add(panel);
            if(!layout.TryGetValue(grid,out var items)){items=new();layout[grid]=items;}
            items.Add((panel,f.Wide));
        }
        void LayoutForms()
        {
            foreach(var target in layout.Keys) Reflow(target,w.ActualWidth>0?w.ActualWidth<690:w.Width<690);
        }
        bool? wasNarrow=null;
        void ReflowIfNeeded()
        {
            bool small=(w.ActualWidth>0?w.ActualWidth:w.Width)<690;
            if(wasNarrow==small)return;
            wasNarrow=small;LayoutForms();
        }
        ReflowIfNeeded();
        w.SizeChanged+=(_,_)=>ReflowIfNeeded();
        if(useTabs)
        {
            // Keep personal, academic and optional order/photo tabs in logical order.
            if(catalog.Table=="Graduates") {
                tabs.Items.Clear();
                foreach(string name in new[]{"البيانات الشخصية","البيانات الأكاديمية","الأمر الجامعي والصورة"})
                    if(sectionTabs.TryGetValue(name,out var tab)) tabs.Items.Add(tab);
            }
            tabs.SelectedIndex=0;
        }
        Dictionary<string, object?>? result = null;
        Ui.SetDialog(w, useTabs ? tabs : grid, "حفظ", () =>
        {
            var data = new Dictionary<string, object?>();
            foreach (var f in catalog.Fields)
            {
                try
                {
                    var val=controls[f.Name]();
                    if(f.Required && (val==null || string.IsNullOrWhiteSpace(Db.Str(val))))
                        throw new ArgumentException("الحقل مطلوب: " + f.Label);
                    data[f.Name]=val;
                }
                catch
                {
                    if(fieldTabs.TryGetValue(f.Name,out var tab)) tabs.SelectedItem=tab;
                    var panel=fieldPanels[f.Name];
                    panel.UpdateLayout(); panel.BringIntoView();
                    if(panel is Panel p && p.Children.Count>1 && p.Children[1] is Control control) control.Focus();
                    throw;
                }
            }
            // Persist before closing so any validation/database error leaves the entered values intact.
            persist?.Invoke(data);
            result = data;
        });
        return w.ShowDialog() == true ? result : null;
    }
    public static string Permission(Catalog c) => c.Table switch { "Students" or "Courses" => "Students.Edit", "Signatories" => "Signers.Manage", "DocumentTypes" or "GenderRules" => "Templates.Edit", _ => "References.Manage" };
    public static void Save(Db db, UserSession user, Catalog c, Dictionary<string, object?> values, int? id)
    {
        user.Require(Permission(c));
        using var context = db.Context();
        using var tx = context.Database.BeginTransaction(IsolationLevel.Serializable);
        if (c.Table == "GradeScales" && values["Active"] is true)
        {
            var min = (decimal)values["MinScore"]!;
            var max = (decimal)values["MaxScore"]!;
            if (context.Set<GradeScale>().Any(x => x.Active && x.Id != (id ?? -1) && x.MinScore <= max && x.MaxScore >= min))
                throw new ArgumentException("نطاق التقدير يتداخل مع تقدير آخر.");
        }
        if (c.Table == "Signatories" && values.TryGetValue("Signature", out var signature))
            values["SignatureMime"] = signature is byte[] bytes ? ImageValue.Validate(bytes) : null;
        if (c.Table == "Students")
            values["UpdatedAt"] = DateTime.UtcNow;
        var type = HucDocContext.CatalogTypes[c.Table];
        object entity = id == null ? Activator.CreateInstance(type)! : context.Find(type, id.Value) ?? throw new InvalidOperationException("السجل غير موجود.");
        if (id == null)
            context.Add(entity);
        if (c.Table == "Students" && id.HasValue && context.Database.SqlQuery<int>($"SELECT COUNT(*) AS [Value] FROM dbo.Graduates WHERE StudentId={id.Value}").Single() > 0)
            throw new InvalidOperationException("تم ترحيل هذا السجل بالفعل.");
        bool changedState = entity is Student student && values.TryGetValue("StatusId", out var state) && !Equals(student.StatusId, state);
        if (values.Remove("OriginalRowVersion", out var version) && version is byte[] original)
            context.Entry(entity).Property("RowVersion").OriginalValue = original;
        if(values.Remove("OriginalGradeRevision",out var gradeRevision) && gradeRevision is byte[] oldGrade)context.Entry(entity).Property("GradeRevision").OriginalValue=oldGrade;
        foreach (var (key, value) in values)
            context.Entry(entity).Property(key).CurrentValue = value;
        context.AuditEntries.Add(new AuditEntry { UserId = user.Id, ActionName = (id == null ? "Insert " : "Update ") + c.Table, Details = id?.ToString() ?? "New record" });
        context.SaveChanges();
        if (changedState && entity is Student saved)
            context.Database.ExecuteSqlInterpolated($"INSERT dbo.StudentEvents(StudentId,StateId,ByUser) VALUES({saved.Id},{saved.StatusId},{user.Id})");
        tx.Commit();
    }
    public static void Delete(Db db, UserSession user, Catalog catalog, int id)
    {
        user.Require(catalog.Table is "Students" or "Courses" ? "Students.Delete" : Permission(catalog));
        using var context = db.Context();
        using var tx = context.Database.BeginTransaction();
        var e = context.Find(HucDocContext.CatalogTypes[catalog.Table], id) ?? throw new InvalidOperationException("السجل غير موجود.");
        context.Remove(e);
        context.AuditEntries.Add(new AuditEntry { UserId = user.Id, ActionName = "Delete " + catalog.Table, Details = id.ToString() });
        context.SaveChanges();
        tx.Commit();
    }
}
