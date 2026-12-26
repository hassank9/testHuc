using System.Data;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace HucDoc;

public static class Branding
{
    public const string Key="AppLogoBase64";
    public static BitmapSource? Read(Db db)
    {
        var value=Db.Str(db.Scalar("SELECT ValueText FROM dbo.Settings WHERE KeyName=@k",("@k",Key)));
        if(string.IsNullOrWhiteSpace(value))return null;
        if(value.Length>6*1024*1024)throw new ArgumentException("حجم الشعار غير صالح.");
        var bytes=Convert.FromBase64String(value);
        ImageValue.Validate(bytes);
        return PhotoEditor.Decode(bytes);
    }
    public static byte[] Normalize(byte[] bytes)
    {
        ImageValue.Validate(bytes);
        var bitmap=PhotoEditor.Decode(bytes);
        double scale=Math.Min(1,384.0/Math.Max(bitmap.PixelWidth,bitmap.PixelHeight));
        BitmapSource output=scale<1?new TransformedBitmap(bitmap,new ScaleTransform(scale,scale)):bitmap;
        using var ms=new MemoryStream();
        var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(output));encoder.Save(ms);
        return ms.ToArray();
    }
    public static void Save(Db db,UserSession user,byte[]? data)
    {
        user.Require("Settings.Manage");
        var value=data==null?"":Convert.ToBase64String(Normalize(data));
        using var c=db.Open();using var tx=c.BeginTransaction(IsolationLevel.Serializable);
        using var cmd=Db.Command(c,@"UPDATE dbo.Settings SET ValueText=@v WHERE KeyName=@k;
IF @@ROWCOUNT=0 INSERT dbo.Settings(KeyName,ValueText) VALUES(@k,@v);",tx,("@k",Key),("@v",value));
        cmd.ExecuteNonQuery();Db.Audit(c,tx,user.Id,data==null?"Reset application logo":"Update application logo","");tx.Commit();
    }
    public static BitmapSource? SafeRead(Db db){try{return Read(db);}catch{return null;}}
}
public partial class MainWindow
{
    void RefreshBranding()
    {
        var bitmap=Branding.SafeRead(db);AppLogo.Source=bitmap;
        AppLogo.Visibility=bitmap==null?Visibility.Collapsed:Visibility.Visible;
        DefaultLogo.Visibility=bitmap==null?Visibility.Visible:Visibility.Collapsed;
    }
    UIElement BrandingPanel()
    {
        var p=new StackPanel();
        p.Children.Add(Ui.Text("شعار البرنامج",21,true));
        p.Children.Add(Ui.Text("يظهر في واجهة HucDoc لجميع أجهزة الموظفين عند تسجيل الدخول. لا يغير شعارات قوالب Word."));
        var preview=new Image{Width=112,Height=112,Stretch=Stretch.Uniform,HorizontalAlignment=HorizontalAlignment.Left,Source=Branding.SafeRead(db)};
        p.Children.Add(preview);
        var actions=new WrapPanel();
        actions.Children.Add(Ui.Button("اختيار شعار PNG أو JPG",()=>{
            var f=new OpenFileDialog{Filter="Logo image|*.png;*.jpg;*.jpeg"};
            if(f.ShowDialog()!=true)return;
            var file=new FileInfo(f.FileName);if(file.Length>4*1024*1024)throw new ArgumentException("الحد 4 MB");
            var bytes=File.ReadAllBytes(f.FileName);var normalized=Branding.Normalize(bytes);
            if(!Ui.Confirm("حفظ الشعار الجديد مركزياً لجميع الموظفين؟"))return;
            Branding.Save(db,user,normalized);RefreshBranding();preview.Source=AppLogo.Source;Ui.Info("تم تحديث الشعار.");
        },true));
        actions.Children.Add(Ui.Button("استعادة الشعار الافتراضي",()=>{if(!Ui.Confirm("استعادة شعار H الافتراضي؟"))return;Branding.Save(db,user,null);RefreshBranding();preview.Source=null;}));
        actions.Children.Add(Ui.Button("تحديث الشعار من السيرفر",()=>{RefreshBranding();preview.Source=AppLogo.Source;}));
        p.Children.Add(actions);return Ui.Card(p);
    }
}
