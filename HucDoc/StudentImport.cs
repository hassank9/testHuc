using System.Data;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using HucDoc.Models;
using Microsoft.Win32;
using Microsoft.EntityFrameworkCore;
namespace HucDoc;
public partial class MainWindow
{
    void ImportStudents()
    {
        user.Require("Students.Import");
        var file = new OpenFileDialog { Filter = "Excel (*.xlsx)|*.xlsx" };
        if (file.ShowDialog() != true)
            return;
        var book = ExcelFiles.Read(file.FileName);
        var w = Ui.Dialog("استيراد بيانات الطلبة من Excel", 1000, 820);
        var p = new StackPanel();
        p.Children.Add(Ui.Text($"الصفوف: {book.Rows.Count} • اختر العمود المقابل لكل حقل. الصف الأول عناوين.", 17, true));
        var preview = new DataTable();
        for (int i = 0; i < book.Headers.Length; i++)
            preview.Columns.Add("C" + i);
        foreach (var row in book.Rows.Take(8))
            preview.Rows.Add(row.Cast<object>().ToArray());
        var view = Ui.Grid(preview, book.Headers.Select((x, i) => ("C" + i, string.IsNullOrWhiteSpace(x) ? "عمود " + (i + 1) : x)).ToArray());
        view.Height = 280;
        p.Children.Add(view);
        var fields = Catalogs.Students.Fields.Where(f => f.Name != "Active").ToArray();
        var choices = new List<Choice> { new(-1, "— تجاهل —") };
        choices.AddRange(book.Headers.Select((x, i) => new Choice(i, $"{i + 1}. {x}")));
        var mapping = new Dictionary<Field, ComboBox>();
        var grid = new System.Windows.Controls.Primitives.UniformGrid { Columns = 3 };
        static string N(string s) => s.Trim().Replace("_", "").Replace(" ", "").ToLowerInvariant();
        foreach (var f in fields)
        {
            var field = new StackPanel { Margin = new Thickness(6) };
            int matched = Array.FindIndex(book.Headers, x => N(x) == N(f.Name) || N(x) == N(f.Label) || f.Name == "NameAr" && N(x) == "الاسم" || f.Name == "StudentNo" && N(x) == "الرقمالجامعي");
            var combo = new ComboBox { ItemsSource = choices, DisplayMemberPath = "Label", SelectedValuePath = "Value", SelectedValue = matched };
            Ui.Label(field, f.Label, combo);
            grid.Children.Add(field);
            mapping[f] = combo;
        }
        p.Children.Add(grid);
        var update = new CheckBox { Content = "تحديث الطالب الموجود بناءً على الرقم الجامعي (بدلاً من رفض التكرار)", Margin = new Thickness(0, 8, 0, 8) };
        p.Children.Add(update);
        Ui.SetDialog(w, p, "تحقق ثم استيراد", () =>
        {
            user.Require("Students.Import");
            if ((int)(mapping.First(x => x.Key.Name == "NameAr").Value.SelectedValue ?? -1) < 0)
                throw new ArgumentException("اربط اسم الطالب بالعربية.");
            var lookup = new Dictionary<string, DataTable>();
            foreach (var f in fields.Where(f => f.Type == "lookup"))
            {
                string sql = f.Name switch
                {
                    "DepartmentId" => "SELECT Id,NameAr,NameEn FROM dbo.Departments WHERE Active=1",
                    "ProvinceId" => "SELECT Id,NameAr,NameEn FROM dbo.Provinces WHERE Active=1",
                    "GradeScaleId" => "SELECT Id,NameAr,NameEn FROM dbo.GradeScales WHERE Active=1",
                    _ => "SELECT v.Id,v.NameAr,v.NameEn FROM dbo.ReferenceValues v JOIN dbo.ReferenceTables t ON t.Id=v.TableId WHERE v.Active=1 AND t.Active=1 AND t.Code=@code AND NOT(t.Code='StudentStates' AND v.Code='Graduate')"
                };
                string code = f.Name switch
                {
                    "StatusId" => "StudentStates",
                    "StudyTypeId" => "StudyTypes",
                    "ExamRoundId" => "ExamRounds",
                    "AdmissionChannelId" => "AdmissionChannels",
                    "SchoolBranchId" => "SchoolBranches",
                    _ => ""
                };
                lookup[f.Name] = db.Query(sql, ("@code", code));
            }
            object? Parse(Field f, string value)
            {
                value = value.Trim();
                if (value == "")
                    return null;
                if (f.Type == "lookup")
                {
                    var matches = lookup[f.Name].Rows.Cast<DataRow>().Where(r => string.Equals(value, Db.Str(r["NameAr"]), StringComparison.CurrentCultureIgnoreCase) || string.Equals(value, Db.Str(r["NameEn"]), StringComparison.OrdinalIgnoreCase)).ToArray();
                    if (matches.Length != 1)
                        throw new ArgumentException("قيمة مرجعية غير معروفة أو غير فريدة: " + f.Label + " = " + value);
                    return matches[0]["Id"];
                }
                if (f.Type == "gender")
                    return value.ToLowerInvariant() switch
                    {
                        "ذكر" or "male" or "m" => "Male",
                        "أنثى" or "انثى" or "female" or "f" => "Female",
                        _ => throw new ArgumentException("الجنس غير صالح.")
                    };
                if (f.Type == "int")
                    return int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) ? n : throw new ArgumentException("عدد غير صالح: " + f.Label);
                if (f.Type == "decimal")
                    return decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out var d) ? d : throw new ArgumentException("رقم غير صالح: " + f.Label);
                if (f.Type == "date")
                {
                    if (DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
                        return date.Date;
                    if (double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var oa))
                        return DateTime.FromOADate(oa).Date;
                    throw new ArgumentException("تاريخ غير صالح.");
                }
                return value;
            }
            var parsed = new List<Dictionary<string, object?>>();
            var errors = new List<string>();
            var numbers = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            int index = 1;
            foreach (var line in book.Rows)
            {
                index++;
                try
                {
                    var values = new Dictionary<string, object?>();
                    foreach (var (field, combo) in mapping)
                    {
                        int col = (int)(combo.SelectedValue ?? -1);
                        if (col < 0)
                            continue;
                        var val = Parse(field, line[col]);
                        if (field.Required && val == null)
                            throw new ArgumentException("الحقل المطلوب " + field.Label);
                        values[field.Name] = val;
                    }
                    if (!values.ContainsKey("Gender"))
                        throw new ArgumentException("يجب ربط عمود الجنس.");
                    var n = Db.Str(values.GetValueOrDefault("StudentNo"));
                    if (n != "" && !numbers.Add(n))
                        throw new ArgumentException("رقم جامعي مكرر داخل الملف.");
                    parsed.Add(values);
                }
                catch (Exception ex) { errors.Add($"صف {index}: {ex.Message}"); }
            }
            if (errors.Count > 0)
                throw new ArgumentException("لم يتم استيراد أي سجل. صحح الأخطاء:\n" + string.Join("\n", errors.Take(15)) + (errors.Count > 15 ? "\n..." : ""));
            if (!Ui.Confirm($"تم التحقق من {parsed.Count} سجل. حفظها في قاعدة البيانات؟"))
                throw new InvalidOperationException("أُلغي الاستيراد.");
            using var ctx = db.Context();
            using var tx = ctx.Database.BeginTransaction(IsolationLevel.Serializable);
            int additions = 0, changes = 0;
            foreach (var values in parsed)
            {
                string num = Db.Str(values.GetValueOrDefault("StudentNo"));
                var entity = num == "" ? null : ctx.Students.SingleOrDefault(x => x.StudentNo == num);
                if (entity != null && update.IsChecked != true)
                    throw new ArgumentException("الرقم موجود: " + num);
                if (entity != null && !user.Allows("Students.Edit"))
                    throw new InvalidOperationException("التحديث يحتاج صلاحية تعديل الطلبة.");
                if (entity == null)
                {
                    entity = new Student();
                    ctx.Students.Add(entity);
                    additions++;
                }
                else
                {
                    if (ctx.Database.SqlQuery<int>($"SELECT COUNT(*) AS [Value] FROM dbo.Graduates WHERE StudentId={entity.Id}").Single() > 0)
                        throw new ArgumentException("سبق ترحيل الطالب " + num);
                    changes++;
                }
                foreach (var (key, value) in values)
                    ctx.Entry(entity).Property(key).CurrentValue = value;
                entity.UpdatedAt = DateTime.UtcNow;
            }
            ctx.AuditEntries.Add(new AuditEntry { UserId = user.Id, ActionName = "Import Excel", Details = $"New={additions}; Updated={changes}" });
            ctx.SaveChanges();
            tx.Commit();
            Ui.Info($"تمت إضافة {additions} وتحديث {changes}.");
        });
        w.ShowDialog();
    }
}
