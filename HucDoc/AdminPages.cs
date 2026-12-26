using System.Data;
using System.Windows;
using System.Windows.Controls;
using System.IO;
using System.Globalization;
using Microsoft.Win32;
namespace HucDoc;
public partial class MainWindow
{
    void AuditPage()
    {
        user.Require("Audit.View");
        var data = db.Query("SELECT TOP(5000) a.Id,u.DisplayName,a.ActionName,a.Details,a.HappenedAt FROM dbo.AuditLog a LEFT JOIN dbo.AppUsers u ON u.Id=a.UserId ORDER BY a.Id DESC");
        var columns = new[] { ("DisplayName", "المستخدم"), ("ActionName", "العملية"), ("Details", "التفاصيل"), ("HappenedAt", "UTC") };
        var grid = Ui.Grid(data, columns);
        var bar = new WrapPanel();
        bar.Children.Add(Ui.Button("تحديث", AuditPage));
        bar.Children.Add(Ui.Button("تصدير Excel", () => ExportGrid(grid, columns, "Activity")));
        bar.Children.Add(Ui.Button("PDF", () => ReportPdf.Export("تقرير النشاطات", columns.Select(c => c.Item2).ToArray(), grid.Items.OfType<DataRowView>().Select(r => columns.Select(c => Db.Str(r[c.Item1])).ToArray()))));
        Show("سجل النشاطات", "آخر 5000 عملية • ابحث بالموظف أو العملية", TableLayout(grid, data, bar));
    }
    void UsersPage()
    {
        user.Require("Users.Manage");
        var data = db.Query("SELECT u.Id,u.UserName,u.DisplayName,u.RoleId,r.NameAr RoleLabel,r.Code RoleCode,u.Active FROM dbo.AppUsers u LEFT JOIN dbo.Roles r ON r.Id=u.RoleId ORDER BY u.UserName");
        var grid = Ui.Grid(data, ("UserName", "الحساب"), ("DisplayName", "الاسم"), ("RoleLabel", "الدور"), ("Active", "نشط"));
        var bar = new WrapPanel();
        bar.Children.Add(Ui.Button("+ مستخدم جديد", () => UserDialog(null), true));
        bar.Children.Add(Ui.Button("تعديل الحساب / كلمة المرور", () => UserDialog(Ui.Selected(grid))));
        bar.Children.Add(Ui.Button("الأدوار والصلاحيات", RolesPage));
        Show("المستخدمون", "إدارة الحسابات وإسناد الأدوار المخصصة", TableLayout(grid, data, bar));
    }
    void UserDialog(DataRowView? row)
    {
        user.Require("Users.Manage");
        var w = Ui.Dialog("حساب مستخدم", 590, 590);
        var p = new StackPanel();
        var login = Ui.Input(row == null ? "" : Db.Str(row["UserName"]), true);
        var display = Ui.Input(row == null ? "" : Db.Str(row["DisplayName"]));
        var pass = new PasswordBox();
        var roles = db.Query("SELECT Id,NameAr,Code FROM dbo.Roles WHERE Active=1 ORDER BY NameAr");
        var role = new ComboBox { ItemsSource = roles.DefaultView, DisplayMemberPath = "NameAr", SelectedValuePath = "Id", SelectedValue = row == null ? null : row["RoleId"] };
        if (role.SelectedIndex < 0)
            role.SelectedIndex = 0;
        var active = new CheckBox { Content = "حساب نشط", IsChecked = row == null || Convert.ToBoolean(row["Active"]) };
        Ui.Label(p, "اسم المستخدم", login);
        Ui.Label(p, "الاسم الظاهر", display);
        Ui.Label(p, "الدور", role);
        Ui.Label(p, row == null ? "كلمة المرور (12 محرفاً)" : "كلمة مرور جديدة (اختياري)", pass);
        p.Children.Add(active);
        Ui.SetDialog(w, p, "حفظ", () =>
        {
            if (login.Text.Trim().Length == 0 || display.Text.Trim().Length == 0 || role.SelectedValue is not int rid)
                throw new ArgumentException("أكمل الحقول.");
            int id = row == null ? -1 : Db.Id(row);
            string code = Db.Str((role.SelectedItem as DataRowView)?["Code"]);
            bool enabled = active.IsChecked == true;
            if (!user.Admin)
            {
                var proposed = db.Query("SELECT p.Code FROM dbo.RolePermissions rp JOIN dbo.Permissions p ON p.Id=rp.PermissionId WHERE rp.RoleId=@i", ("@i", rid)).Rows.Cast<DataRow>().Select(r => Db.Str(r[0]));
                if (proposed.Any(x => !user.Allows(x)))
                    throw new InvalidOperationException("لا يمكن منح صلاحية لا تملكها.");
                if (row != null)
                {
                    var current = db.Query("SELECT p.Code FROM dbo.RolePermissions rp JOIN dbo.Permissions p ON p.Id=rp.PermissionId WHERE rp.RoleId=@i", ("@i", row["RoleId"])).Rows.Cast<DataRow>().Select(r => Db.Str(r[0]));
                    if (current.Any(x => !user.Allows(x)))
                        throw new InvalidOperationException("لا يمكن تعديل مستخدم يمتلك صلاحيات أعلى.");
                }
            }
            if (code == "Admin" && !user.Admin)
                throw new InvalidOperationException("إنشاء حساب مدير محصور بمدير النظام.");
            if (row != null && Db.Str(row["RoleCode"]) == "Admin" && !user.Admin)
                throw new InvalidOperationException("لا يمكن تعديل حساب المدير.");
            if (id == user.Id && (!enabled || rid != Convert.ToInt32(row!["RoleId"])))
                throw new InvalidOperationException("لا يمكن تعطيل الحساب الحالي أو تغيير دوره.");
            using var c = db.Open();
            using var tx = c.BeginTransaction(IsolationLevel.Serializable);
            using (var check = Db.Command(c, "SELECT COUNT(*) FROM dbo.AppUsers u JOIN dbo.Roles r ON r.Id=u.RoleId WHERE u.Active=1 AND r.Code=N'Admin' AND u.Id<>@i", tx, ("@i", id)))
            {
                if (row != null && Db.Str(row["RoleCode"]) == "Admin" && (!enabled || code != "Admin") && Convert.ToInt32(check.ExecuteScalar()) == 0)
                    throw new InvalidOperationException("يجب إبقاء مدير نشط واحد على الأقل.");
            }
            if (row == null || pass.Password.Length > 0)
            {
                var h = Passwords.Create(pass.Password);
                using var cmd = Db.Command(c, row == null ? "INSERT dbo.AppUsers(UserName,DisplayName,RoleName,RoleId,Active,PasswordHash,Salt) VALUES(@n,@d,@old,@r,@a,@h,@s)" : "UPDATE dbo.AppUsers SET UserName=@n,DisplayName=@d,RoleName=@old,RoleId=@r,Active=@a,PasswordHash=@h,Salt=@s WHERE Id=@i", tx, ("@n", login.Text.Trim()), ("@d", display.Text.Trim()), ("@old", code == "Admin" ? "Admin" : "Viewer"), ("@r", rid), ("@a", enabled), ("@h", h.Hash), ("@s", h.Salt), ("@i", id));
                cmd.ExecuteNonQuery();
            }
            else
            {
                using var cmd = Db.Command(c, "UPDATE dbo.AppUsers SET UserName=@n,DisplayName=@d,RoleName=@old,RoleId=@r,Active=@a WHERE Id=@i", tx, ("@n", login.Text.Trim()), ("@d", display.Text.Trim()), ("@old", code == "Admin" ? "Admin" : "Viewer"), ("@r", rid), ("@a", enabled), ("@i", id));
                cmd.ExecuteNonQuery();
            }
            Db.Audit(c, tx, user.Id, "Manage user", login.Text.Trim());
            tx.Commit();
        });
        if (w.ShowDialog() == true)
            UsersPage();
    }
    void RolesPage()
    {
        user.Require("Users.Manage");
        var data = db.Query("SELECT r.*,(SELECT COUNT(*) FROM dbo.RolePermissions p WHERE p.RoleId=r.Id) GrantCount,(SELECT COUNT(*) FROM dbo.AppUsers u WHERE u.RoleId=r.Id) Users FROM dbo.Roles r ORDER BY r.Id");
        var grid = Ui.Grid(data, ("NameAr", "الدور"), ("Code", "الرمز"), ("GrantCount", "الصلاحيات"), ("Users", "المستخدمون"), ("Active", "نشط"));
        var bar = new WrapPanel();
        bar.Children.Add(Ui.Button("+ دور جديد", () => RoleDialog(null), true));
        bar.Children.Add(Ui.Button("تعديل الصلاحيات", () => RoleDialog(Ui.Selected(grid))));
        bar.Children.Add(Ui.Button("حذف دور", () => { user.RequireAdmin(); var r = Ui.Selected(grid); if (Convert.ToBoolean(r["SystemRole"])) throw new InvalidOperationException("لا يمكن حذف دور النظام."); if (Ui.Confirm("حذف الدور؟")) { using var c = db.Open(); using var t = c.BeginTransaction(); using (var d = Db.Command(c, "DELETE dbo.RolePermissions WHERE RoleId=@i", t, ("@i", Db.Id(r)))) d.ExecuteNonQuery(); using (var d = Db.Command(c, "DELETE dbo.Roles WHERE Id=@i", t, ("@i", Db.Id(r)))) d.ExecuteNonQuery(); Db.Audit(c, t, user.Id, "Delete role", Db.Str(r["Code"])); t.Commit(); RolesPage(); } }));
        Show("الأدوار والصلاحيات", "صلاحيات مستقلة حسب الوظيفة", TableLayout(grid, data, bar));
    }
    void RoleDialog(DataRowView? row)
    {
        user.Require("Users.Manage");
        if (row != null && Db.Str(row["Code"]) == "Admin")
            throw new InvalidOperationException("دور المدير محمي.");
        if (!user.Admin)
            throw new InvalidOperationException("تعديل الأدوار والصلاحيات محصور بمدير النظام.");
        var w = Ui.Dialog("تعريف الدور", 740, 850);
        var p = new StackPanel();
        var name = Ui.Input(row == null ? "" : Db.Str(row["NameAr"]));
        var code = Ui.Input(row == null ? "" : Db.Str(row["Code"]), true);
        if (row != null)
            code.IsReadOnly = true;
        Ui.Label(p, "الاسم", name);
        Ui.Label(p, "الرمز", code);
        var active = new CheckBox { Content = "نشط", IsChecked = row == null || Convert.ToBoolean(row["Active"]) };
        p.Children.Add(active);
        var assigned = row == null ? new HashSet<int>() : db.Query("SELECT PermissionId FROM dbo.RolePermissions WHERE RoleId=@i", ("@i", Db.Id(row))).Rows.Cast<DataRow>().Select(r => (int)r[0]).ToHashSet();
        var checks = new Dictionary<int, CheckBox>();
        foreach (DataRow r in db.Query("SELECT * FROM dbo.Permissions ORDER BY Code").Rows)
        {
            int id = (int)r["Id"];
            var ch = new CheckBox { Content = Db.Str(r["NameAr"]) + "  ·  " + Db.Str(r["Code"]), IsChecked = assigned.Contains(id), Margin = new Thickness(8, 7, 0, 7) };
            checks[id] = ch;
            p.Children.Add(ch);
        }
        Ui.SetDialog(w, p, "حفظ الدور", () =>
        {
            if (name.Text.Trim() == "" || code.Text.Trim() == "")
                throw new ArgumentException("الاسم والرمز مطلوبان.");
            using var c = db.Open();
            using var tx = c.BeginTransaction();
            int id;
            if (row == null)
            {
                using var add = Db.Command(c, "INSERT dbo.Roles(Code,NameAr,Active) OUTPUT INSERTED.Id VALUES(@c,@n,@a)", tx, ("@c", code.Text.Trim()), ("@n", name.Text.Trim()), ("@a", active.IsChecked == true));
                id = Convert.ToInt32(add.ExecuteScalar());
            }
            else
            {
                id = Db.Id(row);
                using var edit = Db.Command(c, "UPDATE dbo.Roles SET NameAr=@n,Active=@a WHERE Id=@i", tx, ("@n", name.Text.Trim()), ("@a", active.IsChecked == true), ("@i", id));
                edit.ExecuteNonQuery();
            }
            using (var del = Db.Command(c, "DELETE dbo.RolePermissions WHERE RoleId=@i", tx, ("@i", id)))
                del.ExecuteNonQuery();
            foreach (var (pid, ch) in checks.Where(x => x.Value.IsChecked == true))
            {
                using var cmd = Db.Command(c, "INSERT dbo.RolePermissions VALUES(@i,@p)", tx, ("@i", id), ("@p", pid));
                cmd.ExecuteNonQuery();
            }
            Db.Audit(c, tx, user.Id, "Save role", code.Text.Trim());
            tx.Commit();
        });
        if (w.ShowDialog() == true)
            RolesPage();
    }
    void SettingsPage()
    {
        var p = new StackPanel();
        if (user.Allows("Settings.Manage"))
        {
            p.Children.Add(BrandingPanel());
            var form = new StackPanel();
            var inputs = new Dictionary<string, TextBox>();
            foreach (var (key, label) in new[] { ("InstitutionAr", "اسم المؤسسة بالعربية"), ("InstitutionEn", "اسم المؤسسة بالإنجليزية"), ("AddressAr", "العنوان بالعربية"), ("AddressEn", "العنوان بالإنجليزية"), ("NumberPrefix", "بادئة العدد (اختياري)"), ("NumberDigits", "عدد خانات التسلسل (3 إلى 10)") })
            {
                var box = Ui.Input(GetSetting(key), key.EndsWith("En") || key.StartsWith("Number"));
                inputs[key] = box;
                Ui.Label(form, label, box);
            }
            form.Children.Add(Ui.Button("حفظ الإعدادات", () => { user.Require("Settings.Manage"); if (!int.TryParse(inputs["NumberDigits"].Text, out int n) || n < 3 || n > 10) throw new ArgumentException("عدد الخانات من 3 إلى 10."); WriteSettings(inputs.ToDictionary(x => x.Key, x => x.Value.Text.Trim())); Ui.Info("تم الحفظ."); }, true));
            p.Children.Add(Ui.Card(form));
        }
        if (user.Allows("Backup.Run") || user.Allows("Backup.Restore"))
        {
            var b = new StackPanel();
            b.Children.Add(Ui.Text("النسخ الاحتياطي والاستعادة", 21, true));
            var directory = Ui.Input(GetSetting("BackupDirectory"), true);
            var time = Ui.Input(GetSetting("BackupTime"), true);
            var enabled = new CheckBox { Content = "تفعيل النسخ اليومي المجدول", IsChecked = GetSetting("BackupEnabled") == "true", Margin = new Thickness(0, 9, 0, 9) };
            Ui.Label(b, "مجلد النسخ على جهاز SQL Server (ليس حاسبة الموظف)", directory);
            b.Children.Add(Ui.Text("إذا لم يكن المسار موجوداً، استخدم المجلد الافتراضي لخادم SQL أو أنشئ المجلد على السيرفر وامنح خدمة SQL صلاحية الكتابة.",12));
            Ui.Label(b, "وقت النسخ اليومي HH:mm", time);
            b.Children.Add(enabled);
            if (user.Allows("Backup.Run"))
            {
                b.Children.Add(Ui.Button("استخدام مجلد SQL الافتراضي",()=>{user.Require("Backup.Run");directory.Text=BackupService.DefaultDirectory(db);}));
                b.Children.Add(Ui.Button("حفظ الجدولة", () => { user.Require("Backup.Run"); if (!TimeOnly.TryParseExact(time.Text, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out _)) throw new ArgumentException("الوقت HH:mm."); BackupService.BackupFilename(directory.Text); WriteSettings(new() { { "BackupDirectory", directory.Text.Trim() }, { "BackupTime", time.Text }, { "BackupEnabled", enabled.IsChecked == true ? "true" : "false" } }); Ui.Info("حُفظت الجدولة. فعّل عامل النسخ من Tools على جهاز الخادم مرة واحدة."); }, true));
                b.Children.Add(Ui.Button("نسخ قاعدة البيانات (.bak)", () => { user.Require("Backup.Run"); var path = BackupService.BackupFilename(directory.Text); BackupService.Backup(db, path, user.Id); Ui.Info("تم النسخ على الخادم: " + path); }));
            }
            if(user.Allows("Backup.Run"))
            {
                var status=Ui.Text("",13,true);var full=Ui.Button("نسخ كامل للبرنامج والبيانات (.zip)",()=>{},true);
                full.Click+=async(_,_)=>{try{user.Require("Backup.Run");var save=new Microsoft.Win32.SaveFileDialog{Filter="حزمة HucDoc|*.zip",FileName="HucDoc_Full_"+DateTime.Now.ToString("yyyyMMdd_HHmmss")+".zip"};if(save.ShowDialog()!=true)return;var bak=BackupService.BackupFilename(directory.Text);full.IsEnabled=false;status.Text="جارٍ أخذ النسخة وقراءة ملفاتها والتحقق منها…";await System.Threading.Tasks.Task.Run(()=>FullBackup.Create(db,bak,save.FileName,user.Id));status.Text="اكتمل النسخ الكامل والتحقق من الحزمة.";Ui.Info("حزمة كاملة تم التحقق من محتوياتها: "+save.FileName);}catch(Exception ex){status.Text="تعذر إكمال الحزمة: "+ex.GetBaseException().Message;Ui.Run(()=>throw ex);}finally{full.IsEnabled=true;}};
                b.Children.Add(full);b.Children.Add(status);b.Children.Add(Ui.Text("تشمل الحزمة ملفات تشغيل البرنامج وقاعدة SQL بكامل القوالب والإصدارات والأرشيف والمرفقات. احتفظ بها في موقع محمي، ولا تشاركها عبر قنوات عامة.",13));
            }
            if(user.Allows("Backup.Restore"))b.Children.Add(Ui.Button("استعادة قاعدة من حزمة ZIP",()=>{user.Require("Backup.Restore");var open=new Microsoft.Win32.OpenFileDialog{Filter="حزمة HucDoc|*.zip"};if(open.ShowDialog()!=true)return;var target=Ui.Prompt("استعادة آمنة","اسم قاعدة جديدة يبدأ بـ HucDoc_");if(string.IsNullOrWhiteSpace(target))return;if(!System.Text.RegularExpressions.Regex.IsMatch(target.Trim(),@"^HucDoc_[A-Za-z0-9_]{1,90}$"))throw new ArgumentException("اسم القاعدة غير صالح.");if(!Ui.Confirm("تُستخرج نسخة البيانات إلى مجلد النسخ على الخادم بعد فحص بصمتها، ثم تُستعاد إلى قاعدة جديدة دون تغيير الأصلية. هل تريد المتابعة؟"))return;var bak=FullBackup.ExtractDatabase(db,open.FileName,directory.Text);BackupService.Restore(db,bak,target.Trim(),user.Id);Ui.Info("اكتملت الاستعادة. ملفات تشغيل البرنامج داخل application في الحزمة؛ يمكن استخراجها إلى مجلد جديد عند الحاجة. اتصل بقاعدة الاستعادة من نافذة الاتصال.");}));
            if (user.Allows("Backup.Restore"))
                b.Children.Add(Ui.Button("استعادة إلى قاعدة جديدة", () => { user.Require("Backup.Restore"); var w = Ui.Dialog("استعادة آمنة", 650, 360); var f = new StackPanel(); var source = Ui.Input("", true); var dest = Ui.Input("HucDoc_Recovery_" + DateTime.Now.ToString("yyyyMMdd_HHmm"), true); Ui.Label(f, "المسار الكامل لملف .bak على خادم SQL", source); Ui.Label(f, "اسم قاعدة جديدة (لا يمكن استبدال الأصلية)", dest); Ui.SetDialog(w, f, "استعادة", () => { if (!Ui.Confirm("الاستعادة إلى قاعدة جديدة فقط. هل تريد المتابعة؟")) throw new InvalidOperationException("أُلغيت العملية."); BackupService.Restore(db, source.Text.Trim(), dest.Text.Trim(), user.Id); Ui.Info("اكتملت الاستعادة. غيّر اسم قاعدة البيانات في نافذة الاتصال بعد تسجيل الخروج."); }); w.ShowDialog(); }));
            b.Children.Add(Ui.Text("أعد تثبيت عامل Windows Task Scheduler من Tools مع مسار مجلد تشغيل HucDoc للنسخ الكامل المجدول. تتطلب الاستعادة حساب SQL إداري وصلاحيات الملفات المناسبة."));
            p.Children.Add(Ui.Card(b));
            var history = db.Query("SELECT TOP(25) PathName,RunAt,Success,Message FROM dbo.BackupHistory ORDER BY Id DESC");
            var h = Ui.Grid(history, ("PathName", "المسار"), ("RunAt", "الوقت"), ("Success", "نجاح"), ("Message", "النتيجة"));
            h.Height = 280;
            p.Children.Add(h);
        }
        p.Children.Add(Ui.Button("تغيير إعداد الاتصال (إعادة تسجيل الدخول)", () => { LoggedOut = true; Close(); }));
        Show("الإعدادات والنسخ الاحتياطي", "إدارة الإعدادات المركزية واستعادة آمنة دون الكتابة فوق القاعدة", new ScrollViewer { Content = p });
    }
    string GetSetting(string key) => Db.Str(db.Scalar("SELECT ValueText FROM dbo.Settings WHERE KeyName=@k", ("@k", key)));
    void WriteSettings(Dictionary<string, string> values)
    {
        using var c = db.Open();
        using var t = c.BeginTransaction();
        foreach (var (k, v) in values)
        {
            using var cmd = Db.Command(c, "UPDATE dbo.Settings SET ValueText=@v WHERE KeyName=@k", t, ("@v", v), ("@k", k));
            cmd.ExecuteNonQuery();
        }
        Db.Audit(c, t, user.Id, "Update settings", string.Join(",", values.Keys));
        t.Commit();
    }
    void ReportsPage()
    {
        user.Require("Reports.View");
        var today = DateTime.Today;
        var from = new DatePicker { SelectedDate = new DateTime(today.Year, today.Month, 1) };
        var to = new DatePicker { SelectedDate = today };
        var group = new ComboBox { ItemsSource = new[] { new Choice("type", "حسب نوع الوثيقة"), new Choice("department", "حسب القسم"), new Choice("employee", "حسب الموظف"), new Choice("day", "حسب اليوم") }, DisplayMemberPath = "Label", SelectedValuePath = "Value", SelectedIndex = 0, MinWidth = 190 };
        var header = new WrapPanel();
        foreach (var (label, ctrl) in new (string, UIElement)[] { ("من", from), ("إلى", to), ("التجميع", group) })
        {
            var f = new StackPanel { Margin = new Thickness(5), MinWidth = 170 };
            Ui.Label(f, label, ctrl);
            header.Children.Add(f);
        }
        var content = new DockPanel();
        var main = new StackPanel();
        var summary = Ui.Text("", 22, true);
        main.Children.Add(summary);
        var placeholder = new ContentControl();
        main.Children.Add(placeholder);
        var actions = new WrapPanel();
        main.Children.Add(actions);
        void Refresh()
        {
            var a = from.SelectedDate ?? today;
            var b = to.SelectedDate ?? today;
            if (a > b)
                throw new ArgumentException("الفترة غير صحيحة.");
            string key = Db.Str(group.SelectedValue);
            string col = key switch
            {
                "department" => "COALESCE(d.DepartmentName,N'غير محدد')",
                "employee" => "u.DisplayName",
                "day" => "CONVERT(nvarchar(10),d.IssueDate,23)",
                _ => "COALESCE(d.DocumentTypeName,N'غير مصنف')"
            };
            var data = db.Query("SELECT " + col + " Category,COUNT(*) Total,SUM(CASE WHEN d.Status=N'Issued' THEN 1 ELSE 0 END) Issued,SUM(CASE WHEN d.Status=N'Void' THEN 1 ELSE 0 END) VoidCount FROM dbo.IssuedDocuments d JOIN dbo.AppUsers u ON u.Id=d.IssuedBy WHERE d.IssueDate>=@a AND d.IssueDate<=@b GROUP BY " + col + " ORDER BY Total DESC", ("@a", a.Date), ("@b", b.Date));
            summary.Text = "الإجمالي: " + data.Rows.Cast<DataRow>().Sum(r => Convert.ToInt32(r["Total"])).ToString(CultureInfo.InvariantCulture);
            var columns = new[] { ("Category", "البند"), ("Total", "الإجمالي"), ("Issued", "الصادرة"), ("VoidCount", "الملغاة") };
            var grid = Ui.Grid(data, columns);
            grid.Height = 410;
            placeholder.Content = grid;
            actions.Children.Clear();
            actions.Children.Add(Ui.Button("تصدير Excel", () => ExportGrid(grid, columns, "Report"), true));
            actions.Children.Add(Ui.Button("تصدير PDF", () => ReportPdf.Export("تقرير الوثائق " + a.ToString("yyyy-MM-dd") + " — " + b.ToString("yyyy-MM-dd"), columns.Select(c => c.Item2).ToArray(), grid.Items.OfType<DataRowView>().Select(r => columns.Select(c => Db.Str(r[c.Item1])).ToArray()))));
        }
        header.Children.Add(Ui.Button("عرض التقرير", Refresh, true));
        DockPanel.SetDock(header, Dock.Top);
        content.Children.Add(header);
        content.Children.Add(main);
        Refresh();
        Show("التقارير والإحصائيات", "حدد المدة والتجميع ثم صدّر التقرير", content);
    }
}
