using Microsoft.Data.SqlClient;
using System.Data;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace HucDoc;

/// <summary>Read-only diagnostics. No database data, network configuration or privileges are modified.</summary>
public static class ServerDiagnostics
{
    public static string LocalAddresses()
    {
        try
        {
            var addresses = NetworkInterface.GetAllNetworkInterfaces()
                .Where(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType != NetworkInterfaceType.Loopback)
                .SelectMany(n => n.GetIPProperties().UnicastAddresses)
                .Select(a => a.Address).Where(a => a.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(a))
                .Select(a => a.ToString()).Distinct().ToArray();
            return addresses.Length == 0 ? "لا يوجد عنوان IPv4 متاح" : string.Join("  •  ", addresses);
        }
        catch { return "تعذر قراءة عناوين الشبكة"; }
    }
    public sealed record Result(bool Ready, string Message);
    public static Result Inspect(Db db)
    {
        var lines = new List<string>();
        bool ready = true;
        try
        {
            using var c = db.Open();
            lines.Add("✓ تم فتح الاتصال بقاعدة البيانات: " + c.Database);
            using (var cmd = Db.Command(c, "SELECT CONVERT(nvarchar(128),SERVERPROPERTY('ServerName')),CONVERT(nvarchar(40),CONNECTIONPROPERTY('net_transport')),CONVERT(nvarchar(48),CONNECTIONPROPERTY('local_net_address')),CONVERT(nvarchar(10),CONNECTIONPROPERTY('local_tcp_port'))"))
            {
                cmd.CommandTimeout = 10;
                using var reader = cmd.ExecuteReader();
                if (reader.Read())
                    lines.Add("الخادم الفعلي: " + Db.Str(reader.GetValue(0)) + "  |  " + Db.Str(reader.GetValue(1)) + "  " + Db.Str(reader.GetValue(2)) + ":" + Db.Str(reader.GetValue(3)));
            }
            using (var schema = Db.Command(c,"SELECT MAX(Version) FROM dbo.SchemaInfo"))
            {
                schema.CommandTimeout=10;
                int version = Convert.ToInt32(schema.ExecuteScalar());
                lines.Add((version==Db.SchemaVersion?"✓ ":"✗ ")+"إصدار القاعدة: " + version + " (المطلوب " + Db.SchemaVersion + ")");
                if(version!=Db.SchemaVersion)
                {
                    lines.Add("راجع Database/00_READ_FIRST.txt. للإصدار 6 نفّذ 10_Upgrade_v6_1.sql على الخادم بعد النسخ الاحتياطي.");
                    return new(false,string.Join("\n",lines));
                }
            }
            foreach(var (label,sql) in new (string,string)[]{
                ("الطلبة والخريجون","SELECT TOP(0) s.Id,g.StudentId,g.OrderId FROM dbo.Students s LEFT JOIN dbo.Graduates g ON g.StudentId=s.Id"),
                ("الأقسام والمواد والدرجات","SELECT TOP(0) d.Id,c.Id,sub.Id FROM dbo.Departments d CROSS JOIN dbo.Courses c CROSS JOIN dbo.Subjects sub"),
                ("أنواع الوثائق والقوالب والحقول","SELECT TOP(0) t.Id,t.Content,t.BoundContent FROM dbo.Templates t CROSS JOIN dbo.DocumentTypes dt CROSS JOIN dbo.TemplateVariables tv"),
                ("المعاملات والأرشيف","SELECT TOP(0) r.Id,i.Id,i.Content,i.PdfContent FROM dbo.DocumentRequests r CROSS JOIN dbo.IssuedDocuments i"),
                ("المستخدمون والجداول المرجعية","SELECT TOP(0) a.Id,v.Id,g.Id FROM dbo.AppUsers a CROSS JOIN dbo.ReferenceValues v CROSS JOIN dbo.GeneralFields g"),
                ("المرفقات والأوامر الجامعية","SELECT TOP(0) f.Id,o.Id,f.Content FROM dbo.StudentFiles f CROSS JOIN dbo.UniversityOrders o")})
            {
                try
                {
                    using var cmd=Db.Command(c,sql);cmd.CommandTimeout=10;
                    using var reader=cmd.ExecuteReader();
                    lines.Add("✓ إمكانية قراءة "+label);
                }
                catch(Exception ex){ready=false;lines.Add("✗ "+label+": "+ex.GetBaseException().Message);}
            }
            try
            {
                using var cmd=Db.Command(c, "SELECT TOP(1) COALESCE(BoundContent,Content) FROM dbo.Templates WHERE Active=1 AND Removed=0 ORDER BY Id");
                cmd.CommandTimeout=10;
                var data=cmd.ExecuteScalar();
                if(data==null) lines.Add("• لا توجد قوالب منشورة للاختبار؛ استورد قالباً أولاً.");
                else if(data is byte[] bytes && bytes.Length>0)
                    lines.Add("✓ تم استدعاء ملف Word من قاعدة البيانات المركزية ("+bytes.Length+" بايت).");
                else {ready=false;lines.Add("✗ ملف القالب المستدعى فارغ.");}
            }
            catch(Exception ex){ready=false;lines.Add("✗ استدعاء ملف Word: "+ex.GetBaseException().Message);}
            lines.Add("اختبار قراءة فقط؛ لا يؤكد صلاحيات الكتابة أو الطباعة. صلاحيات الموظف تحدد بعد تسجيل دخول HucDoc.");
            return new(ready,string.Join("\n",lines));
        }
        catch(Exception ex)
        {
            lines.Add("✗ تعذر إكمال الاتصال: "+ex.GetBaseException().Message);
            lines.Add("تحقق من عنوان IP والمنفذ وجدار الحماية وتشغيل SQL Server والمصادقة والشهادة.");
            return new(false,string.Join("\n",lines));
        }
    }
}

public sealed class ConnectionEditor : StackPanel
{
    readonly TextBox server, database, login;
    readonly PasswordBox pass;
    readonly CheckBox integrated, trust;
    public ConnectionEditor(ConnectionSettings settings)
    {
        FlowDirection=FlowDirection.RightToLeft;
        server=Ui.Input(settings.Server,true); Ui.Label(this,"اسم الخادم أو IP والمنفذ",server);
        Children.Add(Ui.Text("مثال: 192.168.1.10,1433 أو SERVER\\INSTANCE. استخدم عنوان الحاسوب المركزي، لا عنوان هذا الجهاز.",12));
        database=Ui.Input(settings.Database,true); Ui.Label(this,"اسم قاعدة البيانات",database);
        integrated=new CheckBox{Content="مصادقة Windows (إذا أُعدت على الشبكة)",IsChecked=settings.Integrated,Margin=new Thickness(0,9,0,8)};
        Children.Add(integrated);
        login=Ui.Input(settings.UserName,true);Ui.Label(this,"اسم مستخدم SQL",login);
        pass=new PasswordBox{FlowDirection=FlowDirection.LeftToRight};Ui.Label(this,"كلمة مرور SQL (لا تُحفظ على الجهاز)",pass);
        void Toggle(){login.IsEnabled=pass.IsEnabled=integrated.IsChecked!=true;}
        integrated.Checked+=(_,_)=>Toggle();integrated.Unchecked+=(_,_)=>Toggle();Toggle();
        trust=new CheckBox{Content="الثقة بشهادة الخادم — اختبار محلي فقط",IsChecked=settings.TrustCertificate,Margin=new Thickness(0,7,0,8)};
        Children.Add(trust);
    }
    public (ConnectionSettings Settings, Db Db) Candidate()
    {
        var s=new ConnectionSettings(server.Text.Trim(),database.Text.Trim(),integrated.IsChecked==true,login.Text.Trim(),trust.IsChecked==true);
        return (s,new Db(s.Build(pass.Password)));
    }
}
public partial class MainWindow
{
    public Db? NextConnection {get;private set;}
    void ServerPage()
    {
        var tabs=new TabControl{HorizontalContentAlignment=HorizontalAlignment.Stretch,VerticalContentAlignment=VerticalAlignment.Stretch};
        var info=db.ConnectionInfo;
        var current=new StackPanel{Margin=new Thickness(10)};
        current.Children.Add(Ui.Text("الاتصال الحالي",21,true));
        current.Children.Add(Ui.Text("الخادم: "+info.DataSource,15,true));
        current.Children.Add(Ui.Text("قاعدة البيانات: "+info.InitialCatalog));
        current.Children.Add(Ui.Text("المصادقة: "+(info.IntegratedSecurity?"Windows":"SQL")));
        current.Children.Add(Ui.Text("IPv4 لهذا الحاسوب: "+ServerDiagnostics.LocalAddresses()));
        var result=Ui.Text("اضغط اختبار الاتصال للتحقق من السيرفر والقوالب وبيانات النظام.",14);
        var test=Ui.Button("اختبار الاتصال الحالي",()=>{},true);
        test.Command=null;
        test.Click+=async (_,_)=>{
            test.IsEnabled=false;result.Text="جارٍ فحص الاتصال وقراءة القوالب المركزية...";
            try{
                var r=await Task.Run(()=>ServerDiagnostics.Inspect(db));
                result.Text=r.Message; SetConnectionStatus(r.Ready);
            }catch(Exception ex){result.Text=ex.GetBaseException().Message;SetConnectionStatus(false);}
            finally{test.IsEnabled=true;}
        };
        current.Children.Add(test);current.Children.Add(Ui.Card(result));
        tabs.Items.Add(new TabItem{Header="حالة الاتصال",Content=Ui.Scroll(current)});
        var settings=new StackPanel{Margin=new Thickness(10)};
        settings.Children.Add(Ui.Text("إعدادات هذا الجهاز",21,true));
        settings.Children.Add(Ui.Text("اختبر الاتصال أولاً. تغيير الخادم يتطلب تسجيل الدخول مجدداً إلى قاعدة البيانات الجديدة."));
        var editor=new ConnectionEditor(new ConnectionSettings(info.DataSource,info.InitialCatalog,info.IntegratedSecurity,info.UserID,info.TrustServerCertificate));
        settings.Children.Add(editor);
        var row=new WrapPanel();
        var probe=Ui.Button("اختبار الإعدادات",()=>{});
        var apply=Ui.Button("حفظ والاتصال بالسيرفر",()=>{},true);
        probe.Command=apply.Command=null;
        var output=Ui.Text("");
        async Task Check(bool change){
            probe.IsEnabled=apply.IsEnabled=editor.IsEnabled=false;
            try{
                var candidate=editor.Candidate();
                output.Text="جارٍ الاتصال...";
                var r=await Task.Run(()=>ServerDiagnostics.Inspect(candidate.Db));output.Text=r.Message;
                if(change&&r.Ready&&Ui.Confirm("حفظ إعدادات هذا الجهاز والعودة إلى تسجيل الدخول على الخادم المحدد؟")){
                    candidate.Settings.Save();
                    NextConnection=candidate.Db;LoggedOut=true;Close();
                }
            }catch(Exception ex){output.Text=ex.GetBaseException().Message;}
            finally{probe.IsEnabled=apply.IsEnabled=editor.IsEnabled=true;}
        }
        probe.Click+=async(_,_)=>await Check(false);apply.Click+=async(_,_)=>await Check(true);
        row.Children.Add(probe);row.Children.Add(apply);
        settings.Children.Add(row);settings.Children.Add(Ui.Card(output));
        tabs.Items.Add(new TabItem{Header="تغيير الخادم",Content=Ui.Scroll(settings)});
        var help=new StackPanel{Margin=new Thickness(12)};
        help.Children.Add(Ui.Text("إعداد الحاسوب المركزي",21,true));
        foreach(var instruction in new[]{
            "1. ثبّت SQL Server على الحاسوب المركزي وأنشئ قاعدة HucDoc أو حدّثها إلى مخطط 7. لا تنفّذ سكربت إنشاء قاعدة جديدة فوق بيانات قائمة.",
            "2. في SQL Server Configuration Manager فعّل TCP/IP للمثيل الصحيح، وحدد منفذاً ثابتاً (مثل 1433 إذا كان متاحاً)، ثم أعد تشغيل خدمة SQL Server.",
            "3. افتح المنفذ المختار في جدار حماية Windows للشبكة الداخلية المصرح بها فقط. لا تعرض SQL Server للإنترنت.",
            "4. اضبط حسابات SQL/Windows المخصصة للتطبيق وصلاحيات قاعدة HucDoc حسب إدارة المؤسسة، ولا توزع حساب sa. استخدم شهادة موثوقة؛ تفعيل الثقة بالشهادة مناسب للاختبار المحلي فقط.",
            "5. اعرف IPv4 للحاسوب المركزي عبر ipconfig (أو تبويب حالة الاتصال على الجهاز المركزي). يفضل عنوان ثابت أو حجز DHCP.",
            "6. على كل جهاز موظف: أدخل IP,port واسم القاعدة وبيانات الاتصال، ثم اختبر واحفظ. سجل دخول الموظف في HucDoc.",
            "7. القوالب والروابط والمرفقات والوثائق محفوظة في SQL Server. لا تحتاج إلى مشاركة مجلد Word. استخدم Microsoft Word محلياً للمعاينة والطباعة."
        })help.Children.Add(Ui.Text(instruction,15));
        tabs.Items.Add(new TabItem{Header="إعداد الشبكة LAN",Content=Ui.Scroll(help)});
        Show("الاتصال بالسيرفر","فحص الاتصال المركزي وإعداد أجهزة الموظفين",tabs);
    }
    void SetConnectionStatus(bool ok)
    {
        ConnectionBadge.Text=ok?"متصل بالخادم":"تعذر الاتصال / الفحص";
        ConnectionBadge.Foreground=ok?Brushes.SeaGreen:Brushes.Firebrick;
        ConnectionDot.Fill=ConnectionBadge.Foreground;
        ConnectionStatus.Background=ok?new SolidColorBrush(Color.FromRgb(234,248,240)):new SolidColorBrush(Color.FromRgb(255,235,236));
    }
}
