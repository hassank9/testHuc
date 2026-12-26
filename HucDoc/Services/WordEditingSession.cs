using System.IO;
using System.Runtime.InteropServices;

namespace HucDoc;

// All commands target one private working DOCX and never use the global active Word instance.
internal sealed class WordEditingSession : IDisposable
{
    readonly string directory, path;
    object? application, document;
    bool disposed;
    public WordEditingSession(byte[] master)
    {
        var type = Type.GetTypeFromProgID("Word.Application") ?? throw new InvalidOperationException("الربط داخل Word يتطلب Microsoft Word المكتبي مثبتاً على Windows.");
        directory = Path.Combine(Path.GetTempPath(), "HucDoc_binding", Guid.NewGuid().ToString("N"));
        path = Path.Combine(directory, "HucDoc_Working.docx");
        Directory.CreateDirectory(directory);
        try
        {
            File.WriteAllBytes(path, master);
            application = Activator.CreateInstance(type) ?? throw new InvalidOperationException("تعذر تشغيل Word.");
            dynamic app = application;
            // Restore the original option after opening; never enable macros or bypass Protected View.
            int prior = (int)app.AutomationSecurity;
            try
            {
                app.AutomationSecurity = 3; // msoAutomationSecurityForceDisable
                app.Visible = true;
                document = app.Documents.Open(FileName: path, ConfirmConversions: false, ReadOnly: false, AddToRecentFiles: false, Visible: true);
            }
            finally { app.AutomationSecurity = prior; }
            dynamic doc = OwnedDocument();
            if ((bool)doc.ReadOnly)
                throw new InvalidOperationException("فتح Word نسخة العمل للقراءة فقط. أغلقها وحاول ثانية.");
            doc.Activate();
            app.Activate();
        }
        catch { Dispose(); throw; }
    }
    static bool SamePath(string? a, string b)
    {
        if (string.IsNullOrWhiteSpace(a))
            return false;
        try
        {
            return string.Equals(Path.GetFullPath(a), Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase);
        }
        catch { return false; }
    }
    dynamic OwnedDocument()
    {
        if (disposed || document == null)
            throw new InvalidOperationException("جلسة Word غير مفتوحة.");
        dynamic doc = document;
        try
        {
            if (!SamePath((string)doc.FullName, path))
                throw new InvalidOperationException("تغير مسار نسخة العمل داخل Word. لا تستخدم حفظ باسم في جلسة الربط.");
        }
        catch (COMException ex) { throw new InvalidOperationException("أُغلق مستند Word أو لم يعد متاحاً. أعد فتح جلسة النسخة المحفوظة محلياً.", ex); }
        return doc;
    }
    void RequireActive()
    {
        OwnedDocument();
        dynamic app = application!;
        if ((int)app.Documents.Count == 0 || !SamePath((string)app.ActiveDocument.FullName, path))
            throw new InvalidOperationException("حدد النص داخل نسخة HucDoc_Working.docx في Word، وليس مستنداً آخر.");
    }
    public bool IsOpen
    {
        get
        {
            try
            {
                OwnedDocument();
                return true;
            }
            catch { return false; }
        }
    }
    public void Activate()
    {
        dynamic doc = OwnedDocument();
        doc.Activate();
        dynamic app = application!;
        app.Activate();
    }
    public void Arrange(double left, double top, double width, double height)
    {
        // Word measures geometry in points; this is a convenience, not a dependency.
        Activate();
        dynamic doc = OwnedDocument();
        dynamic win = doc.ActiveWindow;
        win.WindowState = 0;
        win.Left = (int)(left * .75);
        win.Top = (int)(top * .75);
        win.Width = (int)(width * .75);
        win.Height = (int)(height * .75);
    }
    public byte[] Snapshot()
    {
        dynamic doc = OwnedDocument();
        doc.Save();
        if (!(bool)doc.Saved)
            throw new IOException("لم يكتمل حفظ Word.");
        return ReadLastLocalCopy();
    }
    public byte[] ReadLastLocalCopy()
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        if (stream.Length > 50 * 1024 * 1024)
            throw new InvalidDataException("نسخة العمل تتجاوز 50 MB.");
        using var ms = new MemoryStream();
        stream.CopyTo(ms);
        return ms.ToArray();
    }
    internal sealed class CapturedSelection : IDisposable
    {
        internal readonly WordEditingSession Session;
        internal readonly object Range;
        public readonly string Text;
        internal readonly int Start, End;
        internal CapturedSelection(WordEditingSession session, object range, string text, int start, int end)
        {
            Session = session;
            Range = range;
            Text = text;
            Start = start;
            End = end;
        }
        public void Dispose() => Release(Range);
    }
    public CapturedSelection Capture()
    {
        RequireActive();
        dynamic app = application!;
        dynamic range = app.Selection.Range.Duplicate;
        try
        {
            string sample = (string)range.Text ?? "";
            ValidateRange(range, sample);
            return new CapturedSelection(this, (object)range, sample, (int)range.Start, (int)range.End);
        }
        catch { Release((object)range); throw; }
    }
    void ValidateRange(dynamic range, string sample)
    {
        if (!SamePath((string)range.Document.FullName, path))
            throw new InvalidOperationException("التحديد ليس من مستند القالب.");
        if (string.IsNullOrWhiteSpace(sample) || sample.Length > 5000)
            throw new ArgumentException("ظلّل النص المتغير في Word أولاً (حقل واحد في كل مرة).");
        if (sample.IndexOfAny(new[] { '\r', '\n', '\a', '\v', '\f', '\t' }) >= 0)
            throw new ArgumentException("حدد النص داخل فقرة أو خلية واحدة، دون علامة نهاية الفقرة أو التبويب.");
        int story = (int)range.StoryType;
        if (story < 1 || story > 11 || story == 4)
            throw new ArgumentException("حدد نصاً في المستند أو رأس/تذييل الصفحة، لا التعليقات.");
        dynamic doc = OwnedDocument();
        if ((bool)doc.TrackRevisions || (int)range.Revisions.Count > 0)
            throw new InvalidOperationException("أوقف تعقب التغييرات واقبل أو ارفض التعديلات في نسخة العمل قبل الربط.");
        if ((int)range.Fields.Count > 0 || (int)range.InlineShapes.Count > 0)
            throw new ArgumentException("حدد نصاً عادياً، وليس صورة أو حقل Word خاصاً.");
        if (range.ParentContentControl != null || (int)range.ContentControls.Count > 0)
            throw new ArgumentException("النص مرتبط بعنصر تحكم مسبقاً. أزل الربط السابق أولاً.");
        // A partial overlap at a control boundary is also disallowed.
        dynamic controls = doc.ContentControls;
        for (int i = 1; i <= (int)controls.Count; i++)
        {
            dynamic cc = controls[i];
            dynamic other = cc.Range;
            if ((bool)range.InStory(other) && (int)range.Start < (int)other.End && (int)range.End > (int)other.Start)
                throw new ArgumentException("لا يمكن تداخل حقلين في موضع Word نفسه.");
        }
    }
    public bool IsTableSelection(CapturedSelection selection)
    {
        dynamic range = selection.Range;
        return (int)range.Tables.Count > 0;
    }
    public byte[] Bind(CapturedSelection selection, Definition field)
    {
        if (!ReferenceEquals(selection.Session, this))
            throw new InvalidOperationException("التحديد من جلسة سابقة.");
        string tag = Documents.WordTag(field.Token);
        RequireActive();
        dynamic doc = OwnedDocument();
        dynamic range = selection.Range;
        if ((string)range.Text != selection.Text || (int)range.Start != selection.Start || (int)range.End != selection.End)
            throw new InvalidOperationException("تغير التحديد بعد فتح نافذة الحقل. أعد تحديد النص.");
        ValidateRange(range, selection.Text);
        var before = Documents.InspectBindings(Snapshot()).GetValueOrDefault(field.Token)?.Native ?? 0;
        object? created = null;
        try
        {
            // wdContentControlRichText = 0. Word wraps the original text without replacing its design.
            created = doc.ContentControls.Add(0, range);
            dynamic cc = created;
            cc.Tag = tag;
            cc.Title = field.Label.Length > 64 ? field.Label[..64] : field.Label;
            cc.LockContentControl = false;
            cc.LockContents = false;
            var saved = Snapshot();
            var locations = Documents.InspectBindings(saved);
            if ((locations.GetValueOrDefault(field.Token)?.Native ?? 0) != before + 1)
                throw new InvalidDataException("لم يظهر عنصر الربط الجديد في ملف Word.");
            try
            {
                cc.Range.Select();
            }
            catch {/* binding already saved */}
            return saved;
        }
        catch
        {
            if (created != null)
                try
                {
                    dynamic cc = created;
                    cc.LockContentControl = false;
                    cc.Delete(false);
                    Snapshot();
                }
                catch {/* user may recover last saved local copy */}
            throw;
        }
    }
    public byte[] RemoveNative(string token)
    {
        dynamic doc = OwnedDocument();
        string tag = Documents.WordTag(token);
        dynamic matches = doc.SelectContentControlsByTag(tag);
        for (int i = (int)matches.Count; i >= 1; i--)
        {
            dynamic c = matches[i];
            c.LockContentControl = false;
            c.Delete(false);
        }
        return Snapshot();
    }
    public void JumpTo(string token, int ordinal)
    {
        dynamic doc = OwnedDocument();
        dynamic matches = doc.SelectContentControlsByTag(Documents.WordTag(token));
        int count = (int)matches.Count;
        if (count == 0)
            throw new InvalidOperationException("لا يوجد موضع مرتبط في Word لهذا الحقل.");
        Activate();
        matches[ordinal % count + 1].Range.Select();
    }
    public void UpdateTitle(Definition field)
    {
        dynamic doc = OwnedDocument();
        dynamic matches = doc.SelectContentControlsByTag(Documents.WordTag(field.Token));
        for (int i = 1; i <= (int)matches.Count; i++)
        {
            dynamic c = matches[i];
            c.Title = field.Label.Length > 64 ? field.Label[..64] : field.Label;
        }
    }
    static void Release(object? o)
    {
        if (o != null && Marshal.IsComObject(o))
            try
            {
                Marshal.ReleaseComObject(o);
            }
            catch { }
    }
    public void Dispose()
    {
        if (disposed)
            return;
        disposed = true;
        // Close only our working doc; never close another document or Word instance with user documents.
        if (document != null)
            try
            {
                dynamic doc = document;
                if (SamePath((string)doc.FullName, path))
                    doc.Close(0);
            }
            catch { }
        if (application != null)
            try
            {
                dynamic app = application;
                if ((int)app.Documents.Count == 0)
                    app.Quit(0);
            }
            catch { }
        Release(document);
        Release(application);
        document = null;
        application = null;
        try
        {
            Directory.Delete(directory, true);
        }
        catch { }
    }
}
