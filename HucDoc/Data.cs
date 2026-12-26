using System.Data;
using System.IO;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Data.SqlClient;

namespace HucDoc;

public sealed class Db
{
    readonly string connectionString;
    public Db(string cs) => connectionString = cs;
    public Models.HucDocContext Context() => new(connectionString);
    public SqlConnectionStringBuilder ConnectionInfo
    {
        get
        {
            var info = new SqlConnectionStringBuilder(connectionString);
            info.Password = "";
            return info;
        }
    }
    public const int SchemaVersion = 8;
    public sealed record TypedValue(SqlDbType Type, object? Value, int Size);
    public static TypedValue Typed(SqlDbType type, object? value, int size = 0) => new(type, value, size);
    public SqlConnection Open()
    {
        var c = new SqlConnection(connectionString);
        try { c.Open(); return c; }
        catch { c.Dispose(); throw; }
    }
    public static SqlCommand Command(SqlConnection c, string sql, SqlTransaction? tx = null, params (string Key, object? Value)[] args)
    {
        var cmd = c.CreateCommand();
        cmd.CommandText = sql;
        cmd.Transaction = tx;
        cmd.CommandTimeout = 60;
        foreach (var (key, value) in args)
        {
            if (value is TypedValue typed)
            {
                var parameter = cmd.Parameters.Add(key, typed.Type);
                if (typed.Size != 0) parameter.Size = typed.Size;
                parameter.Value = typed.Value ?? DBNull.Value;
            }
            else cmd.Parameters.AddWithValue(key, value ?? DBNull.Value);
        }
        return cmd;
    }
    public DataTable Query(string sql, params (string, object?)[] args)
    {
        using var c = Open();
        using var cmd = Command(c, sql, null, args);
        using var reader = cmd.ExecuteReader();
        var table = new DataTable();
        table.Load(reader);
        return table;
    }
    public object? Scalar(string sql, params (string, object?)[] args)
    {
        using var c = Open();
        using var cmd = Command(c, sql, null, args);
        var v = cmd.ExecuteScalar();
        return v is DBNull ? null : v;
    }
    public int Exec(string sql, params (string, object?)[] args)
    {
        using var c = Open();
        using var cmd = Command(c, sql, null, args);
        return cmd.ExecuteNonQuery();
    }
    public static void Audit(SqlConnection c, SqlTransaction? tx, int? user, string action, string details)
    {
        using var cmd = Command(c, "INSERT dbo.AuditLog(UserId,ActionName,Details) VALUES(@u,@a,@d)", tx, ("@u", user), ("@a", action), ("@d", details.Length > 1000 ? details[..1000] : details));
        cmd.ExecuteNonQuery();
    }
    public void Audit(int? user, string action, string details)
    {
        using var c = Open();
        Audit(c, null, user, action, details);
    }
    public static string Str(object? v) => v is null or DBNull ? "" : Convert.ToString(v, System.Globalization.CultureInfo.InvariantCulture) ?? "";
    public static int Id(DataRowView row) => Convert.ToInt32(row["Id"]);
    public static Dictionary<string, object?> ToMap(DataRow row) => row.Table.Columns.Cast<DataColumn>().ToDictionary(c => c.ColumnName, c => row[c] is DBNull ? null : row[c], StringComparer.OrdinalIgnoreCase);
}
public sealed record UserSession(int Id, string Name, string Role, string RoleLabel, IReadOnlySet<string> Grants)
{
    public bool Admin => Role == "Admin";
    public bool Allows(string code) => Admin || Grants.Contains(code);
    public bool CanEdit => Allows("Students.Edit") || Allows("Templates.Edit") || Allows("Issue.Create");
    public void Require(string code)
    {
        if (!Allows(code))
            throw new InvalidOperationException("ليست لديك صلاحية تنفيذ هذه العملية: " + code);
    }
    public void RequireAdmin()
    {
        if (!Admin)
            throw new InvalidOperationException("هذه العملية للمدير فقط.");
    }
    public void RequireEdit()
    {
        if (!CanEdit)
            throw new InvalidOperationException("الصلاحية لا تسمح بالتعديل.");
    }
}
public static class Passwords
{
    public static (byte[] Hash, byte[] Salt) Create(string password)
    {
        if (password.Length < 12)
            throw new ArgumentException("كلمة المرور يجب أن تتكون من 12 محرفاً على الأقل.");
        var salt = RandomNumberGenerator.GetBytes(32);
        return (Rfc2898DeriveBytes.Pbkdf2(password, salt, 600000, HashAlgorithmName.SHA256, 32), salt);
    }
    public static bool Verify(string password, byte[] hash, byte[] salt) =>
     CryptographicOperations.FixedTimeEquals(Rfc2898DeriveBytes.Pbkdf2(password, salt, 600000, HashAlgorithmName.SHA256, 32), hash);
}
public record ConnectionSettings(string Server, string Database, bool Integrated, string UserName, bool TrustCertificate)
{
    public static string PathName => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "HucDoc", "connection.json");
    public static ConnectionSettings Load()
    {
        try
        {
            return JsonSerializer.Deserialize<ConnectionSettings>(File.ReadAllText(PathName)) ?? Default;
        }
        catch { return Default; }
    }
    public static ConnectionSettings Default => new(@"localhost\HSK", "HucDoc", true, "", false);
    public void Save()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(PathName)!);
        File.WriteAllText(PathName, JsonSerializer.Serialize(this));
    }
    public string Build(string password)
    {
        if (string.IsNullOrWhiteSpace(Server) || string.IsNullOrWhiteSpace(Database))
            throw new ArgumentException("أدخل اسم الخادم أو عنوان IP واسم قاعدة البيانات.");
        if (!Integrated && (string.IsNullOrWhiteSpace(UserName) || string.IsNullOrEmpty(password)))
            throw new ArgumentException("أدخل اسم مستخدم SQL وكلمة المرور.");
        var b = new SqlConnectionStringBuilder
        {
            DataSource = System.Net.IPAddress.TryParse(Server, out var ip) && ip.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork ? "tcp:" + Server + ",1433" : Server,
            InitialCatalog = Database,
            IntegratedSecurity = Integrated,
            Encrypt = SqlConnectionEncryptOption.Mandatory,
            TrustServerCertificate = TrustCertificate,
            ConnectTimeout = 8,
            ApplicationName = "HucDoc"
        };
        if (!Integrated)
        {
            b.UserID = UserName;
            b.Password = password;
            b.PersistSecurityInfo = false;
        }
        return b.ConnectionString;
    }
}
