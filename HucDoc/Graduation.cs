using System.Data;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using Microsoft.Win32;
using System.IO;
namespace HucDoc;
public partial class MainWindow
{
    void RecordActions(WrapPanel bar, Func<int> id)
    {
        if (user.Allows("Files.View"))
            bar.Children.Add(Ui.Button("المرفقات والنواقص", () => StudentFiles(id())));
        bar.Children.Add(Ui.Button("السجل الأكاديمي", () =>
        {
            var w = Ui.Dialog("الحركات والأوامر", 860, 540);
            var t = db.Query(@"SELECT e.HappenedAt,u.DisplayName,v.NameAr,o.OrderNo,o.OrderDate,o.Subject FROM dbo.StudentEvents e LEFT JOIN dbo.ReferenceValues v ON v.Id=e.StateId LEFT JOIN dbo.UniversityOrders o ON o.Id=e.OrderId LEFT JOIN dbo.AppUsers u ON u.Id=e.ByUser WHERE e.StudentId=@i ORDER BY e.Id DESC", ("@i", id()));
            w.Content = Ui.Grid(t, ("HappenedAt", "التاريخ"), ("DisplayName", "الموظف"), ("NameAr", "الحالة"), ("OrderNo", "الأمر"), ("OrderDate", "تاريخه"), ("Subject", "الموضوع"));
            w.ShowDialog();
        }));
    }
    void GraduatesPage()
    {
        user.Require("Students.View");
        var t = db.Query(@"SELECT g.StudentId Id,g.NameAr,g.NameEn,g.BirthAr,g.BirthEn,d.NameAr Department,g.AdmissionYear,g.GraduationYear,st.NameAr Study,er.NameAr ExamRound,g.GPA,g.RankNo,g.FirstGPA,g.GraduateCount,o.OrderNo,o.OrderDate,u.DisplayName,g.ApprovedAt,CASE WHEN g.Photo IS NULL THEN N'لا' ELSE N'نعم' END PhotoPresent
    FROM dbo.Graduates g JOIN dbo.Departments d ON d.Id=g.DepartmentId JOIN dbo.ReferenceValues st ON st.Id=g.StudyTypeId JOIN dbo.ReferenceValues er ON er.Id=g.ExamRoundId LEFT JOIN dbo.UniversityOrders o ON o.Id=g.OrderId JOIN dbo.AppUsers u ON u.Id=g.ApprovedBy ORDER BY g.ApprovedAt DESC,g.RankNo");
        var grid = Ui.Grid(t, ("NameAr", "اسم الخريج"), ("Department", "القسم"), ("Study", "الدراسة"), ("GraduationYear", "التخرج"), ("ExamRound", "الدور"), ("GPA", "المعدل"), ("RankNo", "التسلسل"), ("FirstGPA", "معدل الأول"), ("GraduateCount", "العدد"), ("OrderNo", "الأمر"), ("OrderDate", "تاريخه"), ("PhotoPresent", "صورة"), ("BirthAr", "التولد والمحافظة"), ("BirthEn", "Birth"), ("AdmissionYear", "القبول"), ("DisplayName", "اعتمد بواسطة"));
        foreach (var c in grid.Columns)
            c.MinWidth = 125;
        grid.Columns[0].MinWidth = 220;
        grid.FrozenColumnCount = 1;
        int Id() => Db.Id(Ui.Selected(grid));
        var bar = new WrapPanel();
        if(user.Allows("Graduates.Approve")){
            bar.Children.Add(Ui.Button("+ إضافة خريج سابق",()=>EditGraduate(null),true));
            bar.Children.Add(Ui.Button("تعديل بيانات الخريج",()=>EditGraduate(Id())));

        }
        if (user.Allows("Issue.Create"))
            bar.Children.Add(Ui.Button("إصدار وثيقة", () => IssuePage(Id()), true));
        bar.Children.Add(Ui.Button("درجات المواد", () => GradeWorkspace(Id())));
        if (user.Allows("Graduates.Approve"))
            bar.Children.Add(Ui.Button("تحديث الصورة", () =>
            {
                var photo = Files5.Pick(true);
                if (photo == null)
                    return;
                int id = Id();
                using var c = db.Open();
                using var tx = c.BeginTransaction();
                using var cmd = Db.Command(c, "UPDATE dbo.Graduates SET Photo=@p WHERE StudentId=@i", tx, ("@p", photo.Value.Bytes), ("@i", id));
                cmd.ExecuteNonQuery();
                Db.Audit(c, tx, user.Id, "Graduate photo", id.ToString());
                tx.Commit();
                GraduatesPage();
            }));
        if (user.Allows("Graduates.Approve"))
            bar.Children.Add(Ui.Button("مسح الصورة", () =>
            {
                int i = Id();
                var file = Files5.Pick(true, true);
                if (!file.HasValue || !Ui.Confirm("اعتماد الصورة الممسوحة؟"))
                    return;
                db.Exec("UPDATE dbo.Graduates SET Photo=@p WHERE StudentId=@i", ("@p", file.Value.Bytes), ("@i", i));
                db.Audit(user.Id, "Scan graduate photo", i.ToString());
                GraduatesPage();
            }));
        bar.Children.Add(Ui.Button("الملف الأكاديمي",()=>StudentProfile(Id(),GraduatesPage),true));grid.MouseDoubleClick+=(_,_)=>Ui.Run(()=>StudentProfile(Id(),GraduatesPage));
        RecordActions(bar, Id);
        bar.Children.Add(Ui.Button("تحديث", GraduatesPage));
        Show("الخريجون", "السجلات المعتمدة حسب القسم والدفعة والأمر الجامعي", TableLayout(grid, t, bar));
    }
    void Promote(int[] ids, Action reload)
    {
        user.Require("Graduates.Approve");
        if (ids.Length == 0)
            throw new ArgumentException("حدد طالباً أو مجموعة طلبة.");
        var t = db.Query(@"SELECT s.Id,s.NameAr,s.StudentNo,s.DepartmentId,s.StudyTypeId,s.AdmissionYear,s.RowVersion,s.GPA,s.RankNo,d.NameAr Department,d.Requirements,d.TrainingRules,st.NameAr Study,s.Stage,s.Stage1,s.Stage2,s.Stage3,s.Stage4,s.Stage5,s.Training,s.Training2,ss.NameAr CurrentState FROM dbo.Students s JOIN dbo.Departments d ON d.Id=s.DepartmentId JOIN dbo.ReferenceValues st ON st.Id=s.StudyTypeId LEFT JOIN dbo.ReferenceValues ss ON ss.Id=s.StatusId WHERE s.Active=1 AND NOT EXISTS(SELECT 1 FROM dbo.Graduates g WHERE g.StudentId=s.Id) AND s.Id IN (" + string.Join(",", ids) + ") ORDER BY s.NameAr");
        if (t.Rows.Count != ids.Length || t.AsEnumerable().Any(r => string.IsNullOrWhiteSpace(Db.Str(r["AdmissionYear"]))))
            throw new ArgumentException("راجع حالة الطالب والقسم ونوع الدراسة وسنة القبول. لا يمكن ترحيل سجل مكرر أو غير نشط.");
        var first = t.Rows[0];
        if (t.AsEnumerable().Any(r => !Equals(r["DepartmentId"], first["DepartmentId"]) || !Equals(r["StudyTypeId"], first["StudyTypeId"])))
            throw new ArgumentException("اختر طلبة من قسم ونوع دراسة واحد لتوحيد بيانات الدفعة.");
        foreach (string col in new[] { "BirthAr", "BirthEn", "Average", "Position", "CheckResult", "PhotoState" })
            t.Columns.Add(col, typeof(string));
        var photos = new Dictionary<int, byte[]>();
        foreach (DataRow r in t.Rows)
        {
            r["Average"] = Db.Str(r["GPA"]);
            r["Position"] = Db.Str(r["RankNo"]);
            r["PhotoState"] = "اختيارية";
        }
        var w = Ui.Dialog("مراجعة واعتماد التخرج", Math.Min(1300, SystemParameters.WorkArea.Width - 30), 850);
        var dock = new DockPanel { Margin = new Thickness(18) };
        var top = new StackPanel();
        DockPanel.SetDock(top, Dock.Top);
        dock.Children.Add(top);
        top.Children.Add(Ui.Text($"{first["Department"]}  •  {first["Study"]}  •  {ids.Length} طالب", 20, true));
        top.Children.Add(Ui.Text("متطلبات القسم والتدريب  " + Db.Str(first["Requirements"]) + "   " + Db.Str(first["TrainingRules"])));
        var common = new WrapPanel();
        top.Children.Add(common);
        void Box(string title, Control input, double width = 178)
        {
            var panel = new StackPanel { Width = width, Margin = new Thickness(4) };
            Ui.Label(panel, title, input);
            common.Children.Add(panel);
        }
        var year = Ui.Input();
        var round = Choices(LookupChoices(db.Query(Catalogs.RefLookup("ExamRounds"))));
        var total = Ui.Input();
        var highest = Ui.Input();
        var orders = Choices(LookupChoices(db.Query("SELECT o.Id,CONCAT(o.OrderNo,'  /  ',CONVERT(char(10),o.OrderDate,23),'  ',o.Subject) Label FROM dbo.UniversityOrders o JOIN dbo.ReferenceValues v ON v.Id=o.TypeId JOIN dbo.ReferenceTables t ON t.Id=v.TableId WHERE t.Code='OrderTypes' AND v.Code='Graduation' ORDER BY o.Id DESC")));
        Box("سنة التخرج", year);
        Box("الدور", round);
        Box("مجموع خريجي الدفعة", total);
        Box("معدل الأول", highest);
        Box("أمر التخرج وتاريخه", orders, 310);
        top.Children.Add(Ui.Text("أدخل التولد والمحافظة باللغتين والمعدل والتسلسل لكل طالب. يمكن تمرير الجدول لمراجعة المراحل والتدريب."));
        var grid = Ui.Grid(t, ("NameAr", "الطالب"), ("CheckResult", "نتيجة الفحص"), ("BirthAr", "التولد والمحافظة عربي"), ("BirthEn", "التولد والمحافظة English"), ("Average", "المعدل"), ("Position", "التسلسل"), ("PhotoState", "الصورة"), ("StudentNo", "الرقم"), ("CurrentState", "الحالة"), ("Stage", "المرحلة"), ("Stage1", "الأولى"), ("Stage2", "الثانية"), ("Stage3", "الثالثة"), ("Stage4", "الرابعة"), ("Stage5", "الخامسة"), ("Training", "التدريب 1"), ("Training2", "التدريب 2"));
        grid.IsReadOnly = false;
        grid.RowHeight = 68;
        grid.FrozenColumnCount = 1;
        grid.CanUserReorderColumns = false;
        for (int i = 0; i < grid.Columns.Count; i++)
        {
            var col = (DataGridTextColumn)grid.Columns[i];
            col.IsReadOnly = i < 2 || i > 5;
            col.MinWidth = i < 4 ? 200 : 110;
        }
        var checks = new WrapPanel();
        var approvals = new[] { "اكتمال المراحل المطلوبة", "اعتماد النتائج والدرجات", "اكتمال المتطلبات الإدارية والأكاديمية" }.Select(x => new CheckBox { Content = x, Margin = new Thickness(8) }).ToList();
        foreach (var ch in approvals)
            checks.Children.Add(ch);
        var bottom = new StackPanel();
        bottom.Children.Add(checks);
        var actions = new WrapPanel();
        bottom.Children.Add(actions);
        DockPanel.SetDock(bottom, Dock.Bottom);
        dock.Children.Add(bottom);
        dock.Children.Add(grid);
        bool Number(string s, out decimal n) => decimal.TryParse(s.Trim(), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out n) && n >= 0 && n <= 100 && decimal.Round(n, 6) == n;
        void Review(bool commit)
        {
            if (!grid.CommitEdit(DataGridEditingUnit.Cell, true) || !grid.CommitEdit(DataGridEditingUnit.Row, true))
                throw new ArgumentException("أكمل الخلية الحالية.");
            if (year.Text.Trim().Length is 0 or > 30 || round.SelectedValue is not int rid || orders.SelectedValue is not int oid || !int.TryParse(total.Text, out int count) || count < ids.Length || !Number(highest.Text, out var high))
                throw new ArgumentException("أكمل بيانات الدفعة واختر أمر تخرج مسجلاً. استخدم النقطة العشرية.");
            int bad = 0;
            foreach (DataRow r in t.Rows)
            {
                var errors = new List<string>();
                if (!Number(Db.Str(r["Average"]), out var avg) || avg > high)
                    errors.Add("المعدل");
                if (!int.TryParse(Db.Str(r["Position"]), out int rank) || rank < 1 || rank > count || rank == 1 && avg != high)
                    errors.Add("التسلسل أو معدل الأول");
                if (new[] { "BirthAr", "BirthEn" }.Any(k => Db.Str(r[k]).Trim().Length is 0 or > 250))
                    errors.Add("التولد والمحافظة");
                if (Missing((int)r["Id"]).Length > 0)
                    errors.Add("مرفقات ناقصة: "+string.Join("، ",Missing((int)r["Id"])));
                r["CheckResult"] = errors.Count == 0 ? "مكتمل" : string.Join("، ", errors);
                if (errors.Count > 0)
                    bad++;
            }
            if (bad > 0)
                throw new ArgumentException($"توجد نواقص في {bad} سجل. راجع عمود الفحص.");
            if (!commit)
            {
                Ui.Info("بيانات الدفعة مكتملة. راجع الإقرارات قبل الاعتماد.");
                return;
            }
            if (approvals.Any(x => x.IsChecked != true))
                throw new ArgumentException("راجع متطلبات التخرج وأكّد الإقرارات الثلاثة.");
            if (!Ui.Confirm($"اعتماد {ids.Length} خريج بموجب {((Choice)orders.SelectedItem).Label}؟"))
                return;
            using var c = db.Open();
            using var tx = c.BeginTransaction(IsolationLevel.Serializable);
            foreach (var r in t.AsEnumerable().OrderBy(x => (int)x["Id"]))
            {
                int id = (int)r["Id"];
                using var cmd = Db.Command(c, @"DECLARE @state int=(SELECT v.Id FROM dbo.ReferenceValues v JOIN dbo.ReferenceTables t ON t.Id=v.TableId WHERE t.Code='StudentStates' AND v.Code='Graduate');
    IF @state IS NULL THROW 51001,N'حالة خريج غير معرفة',1;
    IF EXISTS(SELECT 1 FROM dbo.Graduates WITH(UPDLOCK,HOLDLOCK) WHERE StudentId=@i) THROW 51002,N'تم الترحيل مسبقاً',1;
    IF EXISTS(" + MissingQuery + @") THROW 51003,N'مرفقات مطلوبة ناقصة',1;
    INSERT dbo.Graduates(StudentId,NameAr,NameEn,DepartmentId,StudyTypeId,AdmissionYear,BirthAr,BirthEn,GraduationYear,ExamRoundId,OrderId,GPA,RankNo,GraduateCount,FirstGPA,ApprovedBy)
    SELECT Id,NameAr,NameEn,DepartmentId,StudyTypeId,AdmissionYear,@a,@e,@y,@r,@o,@g,@n,@total,@h,@u FROM dbo.Students WITH(UPDLOCK) WHERE Id=@i AND RowVersion=@rv AND Active=1;
    IF @@ROWCOUNT<>1 THROW 51004,N'تغير سجل الطالب. أعد المراجعة',1;
    UPDATE dbo.Students SET StatusId=@state,UpdatedAt=SYSUTCDATETIME() WHERE Id=@i;
    IF NOT EXISTS(SELECT 1 FROM dbo.OrderStudents WHERE StudentId=@i AND OrderId=@o) INSERT dbo.OrderStudents VALUES(@o,@i);
    INSERT dbo.StudentEvents(StudentId,StateId,OrderId,ByUser) VALUES(@i,@state,@o,@u);", tx,
                 ("@i", id), ("@rv", r["RowVersion"]), ("@u", user.Id), ("@o", oid), ("@r", rid), ("@a", Db.Str(r["BirthAr"]).Trim()), ("@e", Db.Str(r["BirthEn"]).Trim()), ("@y", year.Text.Trim()), ("@g", decimal.Parse(Db.Str(r["Average"]), CultureInfo.InvariantCulture)), ("@n", int.Parse(Db.Str(r["Position"]))), ("@total", count), ("@h", high));
                cmd.ExecuteNonQuery();
                if (photos.TryGetValue(id, out var photo))
                {
                    using var pic = Db.Command(c, "UPDATE dbo.Graduates SET Photo=@p WHERE StudentId=@i", tx, ("@p", photo), ("@i", id));
                    pic.ExecuteNonQuery();
                }
                Db.Audit(c, tx, user.Id, "Graduation approved", $"Student {id}, order {oid}, checks confirmed");
            }
            tx.Commit();
            w.DialogResult = true;
        }
        actions.Children.Add(Ui.Button("صورة المحدد", () => { var row = Ui.Selected(grid); var f = Files5.Pick(true); if (f.HasValue) { photos[Db.Id(row)] = f.Value.Bytes; row["PhotoState"] = "مرفقة"; } }));
        actions.Children.Add(Ui.Button("فحص النواقص", () => Review(false)));
        actions.Children.Add(Ui.Button("اعتماد وترحيل الدفعة", () => Review(true), true));
        actions.Children.Add(Ui.Button("إلغاء", () => w.Close()));
        w.Content = dock;
        if (w.ShowDialog() == true)
        {
            reload();
            Ui.Info("اعتمدت الدفعة وحُفظ السجل الدراسي.");
        }
    }
}
