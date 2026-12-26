using System.Data;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Diagnostics;
namespace HucDoc;

public partial class MainWindow
{
    public static void CleanOldPreviewCopies()
    {
        var parent = Path.Combine(Path.GetTempPath(), "HucDoc_preview");
        if (!Directory.Exists(parent))
            return;
        foreach (var dir in Directory.EnumerateDirectories(parent))
            try
            {
                if (Guid.TryParseExact(Path.GetFileName(dir), "N", out _) && Directory.GetLastWriteTimeUtc(dir) < DateTime.UtcNow.AddDays(-1))
                    Directory.Delete(dir, true);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
    }
    static void OpenWordCopy(byte[] bytes, string name)
    {
        // This is an explicit local export to a temporary copy (the shared template is never overwritten).
        var dir = Path.Combine(Path.GetTempPath(), "HucDoc_preview", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, SafeName(name) + ExcelTemplateEngine.Extension(bytes));
        File.WriteAllBytes(path, bytes);
        Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
    }
}
