using System.Data;
using System.Text.RegularExpressions;
namespace HucDoc;
public static class BackupService
{
    static string Bracket(string s) => "[" + s.Replace("]", "]]") + "]";
    static string Lit(string s) => "N'" + s.Replace("'", "''") + "'";
    public static string DefaultDirectory(Db db)
    {
        var path=Db.Str(db.Scalar("SELECT CONVERT(nvarchar(4000),SERVERPROPERTY('InstanceDefaultBackupPath'))"));
        if(string.IsNullOrWhiteSpace(path))throw new InvalidOperationException("تعذر استدعاء مجلد النسخ الافتراضي. حدد مجلداً موجوداً على خادم SQL Server.");
        return path;
    }
    public static string BackupFilename(string directory)
    {
        var path=directory.Trim();
        if(!Regex.IsMatch(path,@"^(?:[A-Za-z]:[\\/]|\\\\[^\\]+\\[^\\]+)"))
            throw new ArgumentException("حدد مساراً كاملاً على خادم SQL Server، وليس مجلداً نسبياً على حاسبة الموظف.");
        return path.TrimEnd('\\','/')+"\\HucDoc_"+DateTime.Now.ToString("yyyyMMdd_HHmmssfff")+"_"+Guid.NewGuid().ToString("N")[..6]+".bak";
    }
    public static void Backup(Db db, string filename, int userId)
    {
        if (!filename.EndsWith(".bak", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("الرجاء تحديد مسار .bak.");
        try
        {
            using var c = db.Open();
            using var cmd = Db.Command(c, "BACKUP DATABASE " + Bracket(c.Database) + " TO DISK=@p WITH COPY_ONLY,CHECKSUM", null, ("@p", filename));
            cmd.CommandTimeout = 0;
            cmd.ExecuteNonQuery();
            using var verify = Db.Command(c, "RESTORE VERIFYONLY FROM DISK=@p WITH CHECKSUM", null, ("@p", filename));
            verify.CommandTimeout = 0;
            verify.ExecuteNonQuery();
            db.Exec("INSERT dbo.BackupHistory(PathName,Success,Message) VALUES(@p,1,N'OK')", ("@p", filename));
            db.Audit(userId, "Backup", filename);
        }
        catch (Exception ex) { try { db.Exec("INSERT dbo.BackupHistory(PathName,Success,Message) VALUES(@p,0,@m)", ("@p", filename), ("@m", ex.Message.Length > 1000 ? ex.Message[..1000] : ex.Message)); } catch { }
            if(ex.Message.Contains("Operating system error 3",StringComparison.OrdinalIgnoreCase)||ex.Message.Contains("Operating system error 2",StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("مجلد النسخ غير موجود على خادم SQL Server. اضغط «استخدام مجلد SQL الافتراضي»، أو أنشئ المجلد على جهاز الخادم وأعد المحاولة. المسار: "+filename);
            if(ex.Message.Contains("Operating system error 5",StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("لا يملك حساب خدمة SQL Server صلاحية الكتابة في مجلد النسخ. امنحه الصلاحية على الخادم أو استخدم مجلد SQL الافتراضي. المسار: "+filename);
            throw;
        }
    }
    public static void Restore(Db db, string filename, string dest, int userId)
    {
        if (!Regex.IsMatch(dest, @"^HucDoc_[A-Za-z0-9_]{1,90}$") || !filename.EndsWith(".bak", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("اسم القاعدة الجديدة يجب أن يبدأ HucDoc_ ومسار النسخة .bak.");
        using var c = db.Open();
        string source = c.Database;
        if (source.Equals(dest, StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("لا يمكن استبدال القاعدة الحالية.");
        c.ChangeDatabase("master");
        using (var check = Db.Command(c, "SELECT DB_ID(@d)", null, ("@d", dest)))
            if (check.ExecuteScalar() is not DBNull and not null)
                throw new InvalidOperationException("اسم القاعدة موجود مسبقاً.");
        using (var verify = Db.Command(c, "RESTORE VERIFYONLY FROM DISK=@p WITH CHECKSUM", null, ("@p", filename)))
        {
            verify.CommandTimeout = 0;
            verify.ExecuteNonQuery();
        }
        var list = new DataTable();
        using (var file = Db.Command(c, "RESTORE FILELISTONLY FROM DISK=@p", null, ("@p", filename)))
        using (var reader = file.ExecuteReader())
            list.Load(reader);
        string root;
        string log;
        using (var roots = Db.Command(c, "SELECT CONVERT(nvarchar(4000),SERVERPROPERTY('InstanceDefaultDataPath')),CONVERT(nvarchar(4000),SERVERPROPERTY('InstanceDefaultLogPath'))"))
        using (var r = roots.ExecuteReader())
        {
            if (!r.Read())
                throw new InvalidOperationException("تعذر قراءة مسارات SQL Server.");
            root = Db.Str(r[0]);
            log = Db.Str(r[1]);
        }
        if (root == "" || log == "")
            throw new InvalidOperationException("لا يمكن تحديد مجلد ملفات SQL.");
        var moves = new List<string>();
        int i = 0;
        string stamp = Guid.NewGuid().ToString("N")[..8];
        foreach (DataRow row in list.Rows)
        {
            string type = Db.Str(row["Type"]);
            if (type != "D" && type != "L")
                throw new InvalidOperationException("نوع ملف النسخة غير مدعوم في الاستعادة المدمجة.");
            var folder = type == "L" ? log : root;
            var path = folder.TrimEnd('\\', '/') + "\\" + dest + "_" + stamp + "_" + (++i) + (type == "L" ? ".ldf" : ".mdf");
            moves.Add("MOVE " + Lit(Db.Str(row["LogicalName"])) + " TO " + Lit(path));
        }
        if (moves.Count == 0)
            throw new InvalidOperationException("النسخة فارغة.");
        using var restore = Db.Command(c, "RESTORE DATABASE " + Bracket(dest) + " FROM DISK=@p WITH RECOVERY,CHECKSUM," + string.Join(",", moves), null, ("@p", filename));
        restore.CommandTimeout = 0;
        restore.ExecuteNonQuery();
        db.Audit(userId, "Restore new database", dest);
    }
}
