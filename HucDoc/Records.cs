using System.Data;
using System.IO;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
namespace HucDoc;
internal static class Files5
{
    public static (string Name, byte[] Bytes)? Pick(bool image = false, bool scan = false)
    {
        if (scan)
        {
            byte[]? Acquire(){
                dynamic dialog = Activator.CreateInstance(Type.GetTypeFromProgID("WIA.CommonDialog") ?? throw new InvalidOperationException("يتطلب ماسحاً يدعم WIA."))!;
                dynamic item=dialog.ShowAcquireImage(1,0,0,"{B96B3CAE-0728-11D3-9D7B-0000F81EF32E}",true,true,false);
                if(item==null)return null;
                byte[] bytes=(byte[])item.FileData.BinaryData;ImageValue.Validate(bytes);return bytes;
            }
            var data=Acquire();if(data==null)return null;
            if(image || !Ui.Confirm("حفظ المسح في ملف PDF؟ اختر لا للحفظ كصورة."))return (ImageValue.Validate(data)=="image/png"?"Scan.png":"Scan.jpg",data);
            var pages=new List<byte[]>{data};
            while(pages.Count<40 && Ui.Confirm("مسح صفحة إضافية؟")){var next=Acquire();if(next==null)break;pages.Add(next);}
            return ("Scan.pdf",ScanPdf.Build(pages));
        }
        var op = new OpenFileDialog { Filter = image ? "Image|*.png;*.jpg;*.jpeg" : "PDF / Image|*.pdf;*.png;*.jpg;*.jpeg" };
        if (op.ShowDialog() != true)
            return null;
        if (new FileInfo(op.FileName).Length > 25 * 1024 * 1024)
            throw new ArgumentException("أقصى حجم للملف 25 MB.");
        var b = File.ReadAllBytes(op.FileName);
        var ext = Path.GetExtension(op.FileName).ToLowerInvariant();
        if (!image && ext == ".pdf")
        {
            if (!b.AsSpan().StartsWith("%PDF-"u8))
                throw new ArgumentException("PDF غير صالح.");
        }
        else if (ext is ".jpg" or ".jpeg" or ".png")
            ImageValue.Validate(b);
        else
            throw new ArgumentException("نوع غير مدعوم.");
        return (Path.GetFileName(op.FileName), b);
    }
    public static void Open(byte[] bytes, string file)
    {
        var ext = Path.GetExtension(file).ToLowerInvariant();
        if (ext is not (".pdf" or ".png" or ".jpg" or ".jpeg"))
            throw new ArgumentException("امتداد غير صالح.");
        var folder = Path.Combine(Path.GetTempPath(), "HucDoc_preview", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, "preview" + ext);
        File.WriteAllBytes(path, bytes);
        Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
    }
}
public partial class MainWindow
{
    const string MissingQuery = @"SELECT r.Category FROM dbo.FileRules r JOIN dbo.Students s ON s.Id=@i
 WHERE (r.DepartmentId IS NULL OR r.DepartmentId=s.DepartmentId) AND (r.ChannelId IS NULL OR r.ChannelId=s.AdmissionChannelId)
 AND (r.StudentId IS NULL OR r.StudentId=s.Id) AND NOT EXISTS(SELECT 1 FROM dbo.StudentFiles f WHERE f.StudentId=@i AND f.Category=r.Category AND f.CurrentFile=1)";
    string[] Missing(int id) => db.Query(MissingQuery, ("@i", id)).AsEnumerable().Select(x => Db.Str(x[0])).Distinct().ToArray();
    void StudentFiles(int id)
    {
        user.Require("Files.View");
        var w = Ui.Dialog("ملف المرفقات • " + Db.Str(db.Scalar("SELECT NameAr FROM dbo.Students WHERE Id=@i", ("@i", id))), 960, 670);
        var cats = "البطاقة الوطنية 1|البطاقة الوطنية 2|بطاقة السكن 1|بطاقة السكن 2|الفحص الطبي|التدريب الصيفي 1|التدريب الصيفي 2|وثيقة الاعدادية 1|وثيقة الاعدادية 2|صحة صدور الوثيقة|تاييد القنوات الخاصة|اخرى".Split('|');
        void Draw()
        {
            var t = db.Query("SELECT f.Id,f.Category,f.FileName,f.AddedAt,u.DisplayName,f.CurrentFile FROM dbo.StudentFiles f JOIN dbo.AppUsers u ON u.Id=f.AddedBy WHERE StudentId=@i ORDER BY f.Id DESC", ("@i", id));
            var grid = Ui.Grid(t, ("Category", "النوع"), ("FileName", "الملف"), ("AddedAt", "الإضافة"), ("DisplayName", "الموظف"), ("CurrentFile", "ساري"));
            var a = new WrapPanel();
            var type = Choices(cats.Select(x => new Choice(x, x)));
            a.Children.Add(type);
            var missing = Missing(id);
            var panel = new DockPanel { Margin = new Thickness(18) };
            var label = Ui.Text(missing.Length == 0 ? "لا توجد نواقص حسب القواعد المسجلة" : "المرفقات المطلوبة الناقصة  •  " + string.Join("، ", missing), 15, true);
            DockPanel.SetDock(label, Dock.Top);
            panel.Children.Add(label);
            void Add(bool replace, bool scan)
            {
                user.Require("Files.Edit");
                var old = replace ? Ui.Selected(grid) : null;
                var file = Files5.Pick(false, scan);
                if (!file.HasValue)
                    return;
                using var c = db.Open();
                using var tx = c.BeginTransaction();
                if (old != null)
                {
                    using var off = Db.Command(c, "UPDATE dbo.StudentFiles SET CurrentFile=0 WHERE Id=@f AND CurrentFile=1 AND StudentId=@i", tx, ("@i", id), ("@f", Db.Id(old)));
                    if (off.ExecuteNonQuery() != 1)
                        throw new ArgumentException("سبق استبدال الملف.");
                }
                using var ins = Db.Command(c, "INSERT dbo.StudentFiles(StudentId,Category,FileName,Content,AddedBy,Replaces) VALUES(@i,@a,@n,@b,@u,@r)", tx, ("@i", id), ("@a", old == null ? type.SelectedValue : old["Category"]), ("@n", file.Value.Name), ("@b", file.Value.Bytes), ("@u", user.Id), ("@r", old == null ? null : Db.Id(old)));
                ins.ExecuteNonQuery();
                Db.Audit(c, tx, user.Id, replace ? "Replace attachment" : "Add attachment", id.ToString());
                tx.Commit();
                Draw();
            }
            if (user.Allows("Files.Edit"))
            {
                a.Children.Add(Ui.Button("إرفاق", () => Add(false, false), true));
                a.Children.Add(Ui.Button("مسح WIA", () => Add(false, true)));
                a.Children.Add(Ui.Button("استبدال", () => Add(true, false)));
            }
            a.Children.Add(Ui.Button("معاينة", () => { var r = Ui.Selected(grid); Files5.Open((byte[])db.Scalar("SELECT Content FROM dbo.StudentFiles WHERE Id=@f AND StudentId=@i", ("@i", id), ("@f", Db.Id(r)))!, Db.Str(r["FileName"])); }));
            if (user.Admin)
                a.Children.Add(Ui.Button("المطلوب", () =>
                {
                    var rules = db.Query("SELECT r.Id,d.NameAr Dept,v.NameAr Channel,s.NameAr Student,r.Category FROM dbo.FileRules r LEFT JOIN dbo.Departments d ON d.Id=r.DepartmentId LEFT JOIN dbo.ReferenceValues v ON v.Id=r.ChannelId LEFT JOIN dbo.Students s ON s.Id=r.StudentId");
                    var g = Ui.Grid(rules, ("Dept", "القسم"), ("Channel", "القناة"), ("Student", "الطالب"), ("Category", "المرفق"));
                    var dlg = Ui.Dialog("قواعد المرفقات • الفراغ يعني الجميع", 780, 500);
                    var scope = Choices(new[] { "الطالب الحالي", "قسم الطالب", "قناة قبوله", "القسم والقناة", "جميع الطلبة" }.Select((x, i) => new Choice(i, x)));
                    var b = new WrapPanel();
                    b.Children.Add(scope);
                    b.Children.Add(Ui.Button("إلزام " + Db.Str(type.SelectedValue), () =>
                    {
                        int n = (int)scope.SelectedValue;
                        if (db.Exec(@"INSERT dbo.FileRules(DepartmentId,ChannelId,StudentId,Category) SELECT CASE WHEN @n IN(1,3) THEN DepartmentId END,CASE WHEN @n IN(2,3) THEN AdmissionChannelId END,CASE WHEN @n=0 THEN Id END,@a FROM dbo.Students WHERE Id=@i AND (@n NOT IN(1,3) OR DepartmentId IS NOT NULL) AND (@n NOT IN(2,3) OR AdmissionChannelId IS NOT NULL)", ("@n", n), ("@i", id), ("@a", type.SelectedValue)) != 1)
                            throw new ArgumentException("أكمل القسم وقناة القبول.");
                        dlg.Close();
                    }));
                    b.Children.Add(Ui.Button("حذف القاعدة", () => { if (Ui.Confirm("حذف القاعدة المحددة؟")) { db.Exec("DELETE dbo.FileRules WHERE Id=@i", ("@i", Db.Id(Ui.Selected(g)))); dlg.Close(); } }));
                    dlg.Content = TableLayout(g, rules, b);
                    dlg.ShowDialog();
                    Draw();
                }));

            panel.Children.Add(TableLayout(grid, t, a));
            w.Content = panel;
        }
        Draw();
        w.ShowDialog();
    }
    void OrdersPage(int[]? ids)
    {
        user.Require("Orders.Edit");
        if (ids is { Length: 0 })
            throw new ArgumentException("حدد طالباً أو أكثر.");
        var t = db.Query(@"SELECT o.Id,o.TypeId,o.OrderNo,o.OrderDate,o.Subject,v.NameAr,o.Ext,(SELECT COUNT(*) FROM dbo.OrderStudents x WHERE x.OrderId=o.Id) Linked FROM dbo.UniversityOrders o JOIN dbo.ReferenceValues v ON v.Id=o.TypeId ORDER BY o.Id DESC");
        var grid = Ui.Grid(t, ("NameAr", "النوع"), ("OrderNo", "العدد"), ("OrderDate", "التاريخ"), ("Subject", "الموضوع"), ("Linked", "الطلبة"), ("Ext", "المرفق"));
        var bar = new WrapPanel();
        bar.Children.Add(Ui.Button("أمر جديد", () =>
        {
            var w = Ui.Dialog("تسجيل أمر جامعي", 560, 570);
            var p = new StackPanel();
            var type = Choices(LookupChoices(db.Query(Catalogs.RefLookup("OrderTypes"))));
            var no = Ui.Input();
            var date = new DatePicker();
            var subject = Ui.Input();
            Ui.Label(p, "نوع الأمر", type);
            Ui.Label(p, "العدد", no);
            Ui.Label(p, "التاريخ", date);
            Ui.Label(p, "الموضوع", subject);
            (string Name, byte[] Bytes)? scan = null;
            var status = Ui.Text("");
            p.Children.Add(Ui.Button("نسخة ممسوحة", () => { scan = Files5.Pick(); status.Text = scan?.Name ?? ""; }));
            p.Children.Add(status);
            Ui.SetDialog(w, p, "حفظ", () =>
            {
                if (type.SelectedValue == null || no.Text.Trim() == "" || date.SelectedDate == null)
                    throw new ArgumentException("أدخل النوع والعدد والتاريخ.");
                using var c = db.Open();
                using var tx = c.BeginTransaction();
                using var cmd = Db.Command(c, "INSERT dbo.UniversityOrders(TypeId,OrderNo,OrderDate,Subject,Scan,Ext) VALUES(@t,@n,@d,@s,@b,@e)", tx, ("@t", type.SelectedValue), ("@n", no.Text.Trim()), ("@d", date.SelectedDate), ("@s", subject.Text), ("@e", Path.GetExtension(scan?.Name)));
                cmd.Parameters.Add("@b", SqlDbType.VarBinary, -1).Value = (object?)scan?.Bytes ?? DBNull.Value;
                cmd.ExecuteNonQuery();
                Db.Audit(c, tx, user.Id, "Create order", no.Text);
                tx.Commit();
            });
            if (w.ShowDialog() == true)
                OrdersPage(ids);
        }, true));
        bar.Children.Add(Ui.Button("تعديل الأمر",()=>{
            var r=Ui.Selected(grid);var id=Db.Id(r);var w=Ui.Dialog("تعديل أمر جامعي",630,520);var p=new StackPanel();
            var no=Ui.Input(Db.Str(r["OrderNo"]),true);var dt=new DatePicker{SelectedDate=(DateTime)r["OrderDate"]};var subject=Ui.Input(Db.Str(r["Subject"]));Ui.Label(p,"العدد",no);Ui.Label(p,"التاريخ",dt);Ui.Label(p,"الموضوع",subject);
            (string Name,byte[] Bytes)? replacement=null;var status=Ui.Text("المرفق الحالي محفوظ");p.Children.Add(Ui.Button("استبدال المرفق",()=>{replacement=Files5.Pick();if(replacement.HasValue)status.Text=replacement.Value.Name;}));p.Children.Add(Ui.Button("مسح مرفق",()=>{replacement=Files5.Pick(false,true);if(replacement.HasValue)status.Text=replacement.Value.Name;}));p.Children.Add(status);
            Ui.SetDialog(w,p,"حفظ",()=>{if(no.Text.Trim()==""||dt.SelectedDate==null)throw new ArgumentException("العدد والتاريخ مطلوبان.");using var c=db.Open();using var tx=c.BeginTransaction(IsolationLevel.Serializable);
                using var cmd=Db.Command(c,@"IF EXISTS(SELECT 1 FROM dbo.Graduates WHERE OrderId=@i) AND (@n<>@old OR @d<>@od) THROW 51001,N'الأمر معتمد لخريجين؛ لا يجوز تغيير العدد أو التاريخ',1;
 UPDATE dbo.UniversityOrders SET OrderNo=@n,OrderDate=@d,Subject=@s,Scan=COALESCE(@b,Scan),Ext=COALESCE(@e,Ext) WHERE Id=@i AND OrderNo=@old AND OrderDate=@od AND ISNULL(Subject,N'')=@os;",tx,("@i",id),("@n",no.Text.Trim()),("@d",dt.SelectedDate),("@s",subject.Text.Trim()),("@b",replacement?.Bytes),("@e",replacement.HasValue?Path.GetExtension(replacement.Value.Name):null),("@old",r["OrderNo"]),("@od",r["OrderDate"]),("@os",Db.Str(r["Subject"])));
                if(cmd.ExecuteNonQuery()!=1)throw new ArgumentException("تغير الأمر لدى موظف آخر.");Db.Audit(c,tx,user.Id,"Correct university order",id.ToString());tx.Commit();});if(w.ShowDialog()==true)OrdersPage(ids);
        }));
        bar.Children.Add(Ui.Button("فتح المرفق", () => { var r = Ui.Selected(grid); if (db.Scalar("SELECT Scan FROM dbo.UniversityOrders WHERE Id=@i", ("@i", Db.Id(r))) is byte[] b) Files5.Open(b, "scan" + Db.Str(r["Ext"])); else Ui.Info("لا يوجد مرفق."); }));
        bar.Children.Add(Ui.Button("الطلبة المرتبطون", () => { var data = db.Query("SELECT s.StudentNo,s.NameAr FROM dbo.OrderStudents x JOIN dbo.Students s ON s.Id=x.StudentId WHERE x.OrderId=@o", ("@o", Db.Id(Ui.Selected(grid)))); var dlg = Ui.Dialog("الطلبة", 600, 520); dlg.Content = Ui.Grid(data, ("StudentNo", "الرقم"), ("NameAr", "الطالب")); dlg.ShowDialog(); }));
        if (ids != null)
            bar.Children.Add(Ui.Button("ربط المحدد بـ " + ids.Length + " طالب", () =>
            {
                var oid = Db.Id(Ui.Selected(grid));
                if (!Ui.Confirm("تأكيد الربط؟"))
                    return;
                using var c = db.Open();
                using var tx = c.BeginTransaction(IsolationLevel.Serializable);
                foreach (var id in ids)
                {
                    using var cmd = Db.Command(c, @"IF NOT EXISTS(SELECT 1 FROM dbo.OrderStudents WHERE OrderId=@o AND StudentId=@i) BEGIN INSERT dbo.OrderStudents VALUES(@o,@i); INSERT dbo.StudentEvents(StudentId,OrderId,ByUser) VALUES(@i,@o,@u); END", tx, ("@i", id), ("@o", oid), ("@u", user.Id));
                    cmd.ExecuteNonQuery();
                }
                Db.Audit(c, tx, user.Id, "Link order", oid.ToString());
                tx.Commit();
                CatalogPage(Catalogs.Students);
            }, true));
        Show("الأوامر الجامعية", "تعريف الأنواع من الجداول المرجعية • ربط الأوامر من صفحة الطلبة", TableLayout(grid, t, bar));
    }
}
