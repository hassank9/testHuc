using System.Data;
using System.Windows;
using System.Windows.Controls;

namespace HucDoc;

public sealed class ConnectionWindow : Window
{
    public Db? Database
    {
        get; private set;
    }
    public ConnectionWindow()
    {
        FlowDirection = FlowDirection.RightToLeft;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Title = "HucDoc | الاتصال بقاعدة البيانات";
        Ui.FitWindow(this, 660, 720);
        var p = new StackPanel { Margin = new Thickness(22) };
        p.Children.Add(Ui.Text("HucDoc", 27, true));
        p.Children.Add(Ui.Text("اتصل بخادم التسجيل المركزي. يمكن استعمال عنوان IP والمنفذ من أي حاسوب على الشبكة."));
        var editor = new ConnectionEditor(ConnectionSettings.Load());
        p.Children.Add(editor);
        var output = Ui.Text("");
        var test=Ui.Button("اختبار الاتصال",()=>{});
        var connect=Ui.Button("اتصال",()=>{},true);
        test.Command=connect.Command=null;
        async Task Check(bool accept)
        {
            test.IsEnabled=connect.IsEnabled=editor.IsEnabled=false;
            try
            {
                var candidate=editor.Candidate();
                output.Text="جارٍ اختبار الاتصال...";
                var r=await Task.Run(()=>ServerDiagnostics.Inspect(candidate.Db));
                output.Text=r.Message;
                if(accept && r.Ready)
                {
                    candidate.Settings.Save();
                    Database=candidate.Db;
                    DialogResult=true;
                }
            }
            catch(Exception ex){output.Text=ex.GetBaseException().Message;}
            finally{test.IsEnabled=connect.IsEnabled=editor.IsEnabled=true;}
        }
        test.Click+=async(_,_)=>await Check(false);
        connect.Click+=async(_,_)=>await Check(true);
        var actions=new WrapPanel();
        actions.Children.Add(connect);actions.Children.Add(test);
        p.Children.Add(actions);p.Children.Add(output);
        Content=Ui.Scroll(p);
    }
}
public sealed class LoginWindow : Window
{
    public UserSession? User
    {
        get; private set;
    }
    public LoginWindow(Db db)
    {
        FlowDirection = FlowDirection.RightToLeft;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Title = "HucDoc | تسجيل الدخول";
        Ui.FitWindow(this,500,545);
        var p = new StackPanel { Margin = new Thickness(28) };
        var logo=Branding.SafeRead(db);
        if(logo!=null)p.Children.Add(new Image{Source=logo,Width=72,Height=72,Stretch=System.Windows.Media.Stretch.Uniform,HorizontalAlignment=HorizontalAlignment.Left});
        bool first = Convert.ToInt32(db.Scalar("SELECT COUNT(*) FROM dbo.AppUsers")) == 0;
        p.Children.Add(Ui.Text(first ? "إنشاء حساب المدير الأول" : "مرحباً بك", 27, true));
        p.Children.Add(Ui.Text(first ? "لن ينشأ حساب افتراضي؛ اختر بيانات دخول آمنة." : "أدخل اسم المستخدم وكلمة المرور."));
        var login = Ui.Input("", true);
        var display = Ui.Input();
        var pass = new PasswordBox { FlowDirection = FlowDirection.LeftToRight };
        Ui.Label(p, "اسم المستخدم", login);
        if (first)
            Ui.Label(p, "الاسم الظاهر", display);
        Ui.Label(p, "كلمة المرور", pass);
        var confirmation = new PasswordBox { FlowDirection = FlowDirection.LeftToRight };
        if (first)
            Ui.Label(p, "تأكيد كلمة المرور", confirmation);
        p.Children.Add(Ui.Button(first ? "إنشاء المدير" : "دخول", () =>
        {
            string name = login.Text.Trim();
            if (name.Length == 0 || name.Length > 80)
                throw new ArgumentException("اسم المستخدم غير صالح.");
            if (first)
            {
                if (string.IsNullOrWhiteSpace(display.Text) || display.Text.Length > 150)
                    throw new ArgumentException("أدخل الاسم الظاهر.");
                if (pass.Password != confirmation.Password)
                    throw new ArgumentException("كلمتا المرور غير متطابقتين.");
                var h = Passwords.Create(pass.Password);
                using var c = db.Open();
                using var tx = c.BeginTransaction(IsolationLevel.Serializable);
                using (var count = Db.Command(c, "SELECT COUNT(*) FROM dbo.AppUsers WITH (UPDLOCK,HOLDLOCK)", tx))
                    if (Convert.ToInt32(count.ExecuteScalar()) != 0)
                        throw new InvalidOperationException("تم إنشاء المدير بالفعل. أعد فتح نافذة الدخول.");
                using var cmd = Db.Command(c, "INSERT dbo.AppUsers(UserName,DisplayName,PasswordHash,Salt,RoleName,RoleId) OUTPUT INSERTED.Id VALUES(@n,@d,@h,@s,N'Admin',(SELECT Id FROM dbo.Roles WHERE Code=N'Admin'))", tx, ("@n", name), ("@d", display.Text.Trim()), ("@h", h.Hash), ("@s", h.Salt));
                int id = Convert.ToInt32(cmd.ExecuteScalar());
                Db.Audit(c, tx, id, "Create first admin", name);
                tx.Commit();
            }
            var table = db.Query("SELECT u.Id,u.DisplayName,u.PasswordHash,u.Salt,r.Code RoleName,r.NameAr RoleLabel,r.Id RoleId FROM dbo.AppUsers u JOIN dbo.Roles r ON r.Id=u.RoleId AND r.Active=1 WHERE u.UserName=@n AND u.Active=1", ("@n", name));
            if (table.Rows.Count != 1 || !Passwords.Verify(pass.Password, (byte[])table.Rows[0]["PasswordHash"], (byte[])table.Rows[0]["Salt"]))
                throw new InvalidOperationException("بيانات الدخول غير صحيحة.");
            var row = table.Rows[0];
            var grants = db.Query("SELECT p.Code FROM dbo.RolePermissions rp JOIN dbo.Permissions p ON p.Id=rp.PermissionId WHERE rp.RoleId=@id", ("@id", row["RoleId"])).Rows.Cast<DataRow>().Select(r => Db.Str(r["Code"])).ToHashSet(StringComparer.Ordinal);
            User = new UserSession((int)row["Id"], Db.Str(row["DisplayName"]), Db.Str(row["RoleName"]), Db.Str(row["RoleLabel"]), grants);
            db.Audit(User.Id, "Login", "");
            DialogResult = true;
        }, true));
        Content = Ui.Scroll(p);
    }
}
