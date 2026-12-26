using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
namespace HucDoc;
public static class FullBackup
{
    // The verified database backup already contains every stored template version,
    // document, PDF, attachment, photo, and central setting (including branding).
    public static void Create(Db db,string serverBak,string destination,int userId)
    {
        var root=Path.GetFullPath(AppContext.BaseDirectory);
        var zip=Path.GetFullPath(destination);
        if(!zip.EndsWith(".zip",StringComparison.OrdinalIgnoreCase)||zip.StartsWith(root,StringComparison.OrdinalIgnoreCase))throw new ArgumentException("اختر ملف ZIP خارج مجلد البرنامج.");
        if(File.Exists(zip))throw new IOException("اختر اسماً جديداً للنسخة؛ لن تُستبدل نسخة سابقة.");
        string machine=Db.Str(db.Scalar("SELECT CONVERT(nvarchar(128),SERVERPROPERTY('MachineName'))"));
        if(!serverBak.StartsWith(@"\\",StringComparison.Ordinal)&&!machine.Equals(Environment.MachineName,StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("لإنشاء الحزمة من حاسبة أخرى، حدد مجلد نسخ مشترك UNC يستطيع خادم SQL الكتابة فيه وهذه الحاسبة القراءة منه، أو شغّل النسخ الكامل على السيرفر.");
        BackupService.Backup(db,serverBak,userId);
        string temp=zip+".partial-"+Guid.NewGuid().ToString("N");
        try
        {
            if(!File.Exists(serverBak))throw new IOException("نجحت نسخة قاعدة البيانات، لكن تعذر قراءة ملفها من هذه الحاسبة. الملف على الخادم: "+serverBak);
            var manifest=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
            using(var fs=File.Create(temp))using(var archive=new ZipArchive(fs,ZipArchiveMode.Create))
            {
                void Add(string path,string name){using var source=File.OpenRead(path);var hash=Convert.ToHexString(SHA256.HashData(source));source.Position=0;var entry=archive.CreateEntry(name,CompressionLevel.Optimal);using(var target=entry.Open())source.CopyTo(target);manifest.Add(name,hash);}
                Add(serverBak,"database/HucDoc.bak");
                var opt=new EnumerationOptions{RecurseSubdirectories=true,AttributesToSkip=FileAttributes.ReparsePoint,IgnoreInaccessible=false};
                foreach(var path in Directory.EnumerateFiles(root,"*",opt))
                {
                    var rel=Path.GetRelativePath(root,path).Replace('\\','/');string ext=Path.GetExtension(path).ToLowerInvariant();
                    if(new[]{".bak",".zip",".tmp",".log",".pdb"}.Contains(ext)||rel.Split('/').Any(x=>x.StartsWith(".partial",StringComparison.OrdinalIgnoreCase)))continue;
                    Add(path,"application/"+rel);
                }
                if(!manifest.Keys.Any(n=>n.Equals("application/HucDoc.exe",StringComparison.OrdinalIgnoreCase)))throw new IOException("لم يُعثر على ملف تشغيل HucDoc.exe في مجلد التطبيق.");
                if(File.Exists(ConnectionSettings.PathName))Add(ConnectionSettings.PathName,"settings/connection.json");
                var m=archive.CreateEntry("manifest.json");using var output=m.Open();JsonSerializer.Serialize(output,new{Version="6.5",CreatedAt=DateTimeOffset.Now,Database=db.ConnectionInfo.InitialCatalog,Files=manifest});
            }
            using(var verify=ZipFile.OpenRead(temp))foreach(var item in manifest)
            {using var input=(verify.GetEntry(item.Key)??throw new IOException("ملف مفقود في الحزمة")).Open();if(!Convert.ToHexString(SHA256.HashData(input)).Equals(item.Value,StringComparison.OrdinalIgnoreCase))throw new IOException("فشل التحقق من "+item.Key);}
            File.Move(temp,zip);
            db.Exec("INSERT dbo.BackupHistory(PathName,Success,Message) VALUES(@p,1,N'Full ZIP verified')",("@p",zip));db.Audit(userId,"Full backup",zip);
        }
        catch(Exception ex){try{if(File.Exists(temp))File.Delete(temp);db.Exec("INSERT dbo.BackupHistory(PathName,Success,Message) VALUES(@p,0,@m)",("@p",zip),("@m",ex.Message.Length>1000?ex.Message[..1000]:ex.Message));}catch{}throw;}
    }
    public static string ExtractDatabase(Db db,string bundle,string serverDirectory)
    {
        var filename=BackupService.BackupFilename(serverDirectory);
        string machine=Db.Str(db.Scalar("SELECT CONVERT(nvarchar(128),SERVERPROPERTY('MachineName'))"));
        if(!filename.StartsWith(@"\\",StringComparison.Ordinal)&&!machine.Equals(Environment.MachineName,StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("حدد مجلد UNC مشترك أو نفّذ الاستعادة على السيرفر.");
        using var zip=ZipFile.OpenRead(bundle);
        var meta=zip.GetEntry("manifest.json")??throw new InvalidDataException("الحزمة لا تحتوي قائمة تحقق HucDoc.");
        if(meta.Length>2_000_000)throw new InvalidDataException("قائمة التحقق غير صالحة.");
        using var stream=meta.Open();using var manifest=JsonDocument.Parse(stream);
        var files=manifest.RootElement.GetProperty("Files");
        string hash=files.GetProperty("database/HucDoc.bak").GetString()??"";
        if(hash.Length!=64)throw new InvalidDataException("بصمة النسخة غير صالحة.");
        var entry=zip.GetEntry("database/HucDoc.bak")??throw new InvalidDataException("نسخة قاعدة البيانات مفقودة.");
        string part=filename+".partial";
        try{using(var src=entry.Open())using(var target=new FileStream(part,FileMode.CreateNew))src.CopyTo(target);
            using(var check=File.OpenRead(part))if(!Convert.ToHexString(SHA256.HashData(check)).Equals(hash,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("ملف قاعدة البيانات لا يطابق بصمة الحزمة.");
            File.Move(part,filename);return filename;
        }catch{try{File.Delete(part);}catch{}throw;}
    }
}
