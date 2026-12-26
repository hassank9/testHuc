using System.Data;
using System.Globalization;
using System.Windows.Controls;
using Microsoft.Win32;
namespace HucDoc;
public partial class MainWindow
{
    void CourseActions(WrapPanel bar, int sid, Action reload)
    {
        if (user.Allows("Students.Edit"))
        {
            bar.Children.Add(Ui.Button("استدعاء مواد القسم", () =>
            {
                using var c = db.Open();
                using var tx = c.BeginTransaction(IsolationLevel.Serializable);
                using var cmd = Db.Command(c, @"INSERT dbo.Courses(StudentId,Stage,Semester,CourseCode,NameAr,NameEn,Credits,SortOrder)
    SELECT s.Id,p.Stage,p.Semester,p.CourseCode,p.NameAr,p.NameEn,p.Credits,p.SortOrder FROM dbo.Students s JOIN dbo.Subjects p ON p.DepartmentId=s.DepartmentId WHERE s.Id=@i AND NOT EXISTS(SELECT 1 FROM dbo.Courses x WHERE x.StudentId=s.Id AND x.NameAr=p.NameAr AND ISNULL(x.Stage,'')=ISNULL(p.Stage,'') AND ISNULL(x.Semester,'')=ISNULL(p.Semester,''))", tx, ("@i", sid));
                int n = cmd.ExecuteNonQuery();
                Db.Audit(c, tx, user.Id, "Load subjects", sid.ToString());
                tx.Commit();
                Ui.Info("أضيفت مواد جديدة بعدد " + n);
                reload();
            }));
            if (user.Allows("Students.Import"))
                bar.Children.Add(Ui.Button("درجات Excel", () =>
                {
                    var op = new OpenFileDialog { Filter = "Excel |*.xlsx" };
                    if (op.ShowDialog() != true)
                        return;
                    var book = ExcelFiles.Read(op.FileName);
                    int code = Array.IndexOf(book.Headers.ToArray(), "CourseCode"), score = Array.IndexOf(book.Headers.ToArray(), "Score");
                    if (code < 0 || score < 0)
                        throw new ArgumentException("يلزم عمودان CourseCode و Score.");
                    if (!Ui.Confirm("تحديث درجات هذا الطالب حسب رمز المادة؟"))
                        return;
                    using var c = db.Open();
                    using var tx = c.BeginTransaction(IsolationLevel.Serializable);
                    var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    foreach (var row in book.Rows)
                    {
                        var k = row[code].Trim();
                        if (k == "" || !seen.Add(k) || !decimal.TryParse(row[score], NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var v) || v < 0 || v > 100 || decimal.Round(v, 2) != v)
                            throw new ArgumentException("رمز مكرر أو درجة غير صحيحة " + k);
                        using var cmd = Db.Command(c, @"UPDATE x SET Score=@v,GradeAr=g.NameAr,GradeEn=g.NameEn FROM dbo.Courses x OUTER APPLY(SELECT TOP 1 NameAr,NameEn FROM dbo.GradeScales WHERE Active=1 AND @v BETWEEN MinScore AND MaxScore ORDER BY MinScore DESC)g WHERE x.StudentId=@i AND x.CourseCode=@k", tx, ("@v", v), ("@i", sid), ("@k", k));
                        if (cmd.ExecuteNonQuery() != 1)
                            throw new ArgumentException("المادة غير موجودة أو رمزها غير فريد " + k);
                    }
                    Db.Audit(c, tx, user.Id, "Import grades", sid.ToString());
                    tx.Commit();
                    reload();
                }));
        }
        bar.Children.Add(Ui.Button("ملخص المعدلات", () =>
        {
            var t = db.Query(@"SELECT Stage,Semester,SUM(Credits) Units,SUM(Score*Credits) Points,CASE WHEN COUNT(Score)=COUNT(*) AND COUNT(Credits)=COUNT(*) THEN CAST(SUM(Score*Credits)/NULLIF(SUM(Credits),0) AS decimal(12,6)) END AverageScore,GROUPING(Semester) StageTotal FROM dbo.Courses WHERE StudentId=@i GROUP BY GROUPING SETS((Stage,Semester),(Stage)) ORDER BY Stage,GROUPING(Semester),Semester", ("@i", sid));
            var win = Ui.Dialog("معدلات حسب الوحدات • للمراجعة", 800, 570);
            var p = new DockPanel();
            var weights = Db.Str(db.Scalar("SELECT WeightRules FROM dbo.Departments d JOIN dbo.Students s ON s.DepartmentId=d.Id WHERE s.Id=@i", ("@i", sid))).Split(',');
            var stages = t.AsEnumerable().Where(r => Convert.ToInt32(r["StageTotal"]) == 1).ToList();
            var nums = weights.Select(x => decimal.TryParse(x.Trim(), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var n) ? n : -1).ToArray();
            string msg = "للمعدل الكلي استخدم أرقام مراحل متتابعة من 1، واضبط الأوزان بالقسم وأكمل الدرجات والوحدات.";
            if (stages.Count == nums.Length && nums.All(x => x >= 0) && nums.Sum() == 100 && stages.All(r => r["AverageScore"] != DBNull.Value) && stages.Select(r => Db.Str(r["Stage"])).OrderBy(x => x).SequenceEqual(Enumerable.Range(1, nums.Length).Select(x => x.ToString()).OrderBy(x => x)))
                msg = "المعدل الموزون للمراجعة  " + stages.Sum(r => Convert.ToDecimal(r["AverageScore"]) * nums[int.Parse(Db.Str(r["Stage"])) - 1] / 100).ToString("0.######");
            foreach (var r in stages)
                r["Semester"] = "إجمالي المرحلة";
            var title = Ui.Text(msg, 16, true);
            DockPanel.SetDock(title, Dock.Top);
            p.Children.Add(title);
            p.Children.Add(Ui.Grid(t, ("Stage", "المرحلة"), ("Semester", "الفصل"), ("Units", "الوحدات"), ("Points", "المجموع المرجح"), ("AverageScore", "المعدل")));
            win.Content = p;
            win.ShowDialog();
        }));
    }
}
