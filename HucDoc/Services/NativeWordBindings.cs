using System.IO;
using System.Text.RegularExpressions;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;

namespace HucDoc;

public sealed record WordFieldLocations(int Native)
{
    public int Total => Native;
}

public static partial class Documents
{
    public const string WordTagPrefix = "HucDoc:";
    public static string WordTag(string token)
    {
        if (!Regex.IsMatch(token, @"^[\p{L}\p{N}_][\p{L}\p{N}_.-]{0,55}$"))
            throw new ArgumentException("معرّف الحقل غير صالح أو طويل جداً.");
        return WordTagPrefix + token;
    }
    static string? NativeToken(SdtElement sdt)
    {
        var tag = sdt.GetFirstChild<SdtProperties>()?.GetFirstChild<Tag>()?.Val?.Value;
        if (tag == null || !tag.StartsWith(WordTagPrefix, StringComparison.OrdinalIgnoreCase))
            return null;
        var token = tag[WordTagPrefix.Length..];
        WordTag(token);
        return token;
    }
    static List<(SdtElement Control, string Key)> NativeControls(OpenXmlElement root)
    {
        var list = new List<(SdtElement, string)>();
        foreach (var s in root.Descendants<SdtElement>())
        {
            var key = NativeToken(s);
            if (key == null)
                continue;
            if (s.Ancestors<SdtElement>().Any() || s.Descendants<SdtElement>().Any())
                throw new InvalidDataException("حقل Word متداخل. أزل الربط المتداخل.");
            if (s is SdtRun inline)
            {
                var content = inline.GetFirstChild<SdtContentRun>();
                if (content == null || content.Descendants<Paragraph>().Any())
                    throw new InvalidDataException("حدد نصاً عادياً داخل فقرة واحدة.");
            }
            else if (s is SdtBlock block)
            {
                var content = block.GetFirstChild<SdtContentBlock>();
                if (content == null || content.ChildElements.Count != 1 || content.FirstChild is not Paragraph)
                    throw new InvalidDataException("لا يمكن ربط مجموعة فقرات أو خلايا كاملة بحقل واحد.");
            }
            else
                throw new InvalidDataException("نوع موضع Word غير مدعوم.");
            if (s.Descendants<Drawing>().Any() || s.Descendants<FieldChar>().Any() || s.Descendants<FieldCode>().Any())
                throw new InvalidDataException("حدد نصاً عادياً، لا صورة أو حقلاً خاصاً في Word.");
            list.Add((s, key));
        }
        return list;
    }
    public static Dictionary<string, WordFieldLocations> InspectBindings(byte[] bytes)
    {
        if(ExcelTemplateEngine.IsExcel(bytes))return ExcelTemplateEngine.Links(bytes).GroupBy(x=>x.Token,StringComparer.OrdinalIgnoreCase).ToDictionary(g=>g.Key,g=>new WordFieldLocations(g.Count()),StringComparer.OrdinalIgnoreCase);
        using var ms = new MemoryStream(bytes);
        using var doc = WordprocessingDocument.Open(ms, false);
        var counts = new Dictionary<string, WordFieldLocations>(StringComparer.OrdinalIgnoreCase);
        foreach (var root in Roots(doc))
            foreach (var (_, key) in NativeControls(root))
                counts[key] = new((counts.GetValueOrDefault(key)?.Native ?? 0) + 1);
        return counts;
    }
    public static Dictionary<string, string> BindingLabels(byte[] bytes)
    {
        if(ExcelTemplateEngine.IsExcel(bytes))return new(StringComparer.OrdinalIgnoreCase);
        using var ms = new MemoryStream(bytes);
        using var doc = WordprocessingDocument.Open(ms, false);
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var root in Roots(doc))
            foreach (var (s, key) in NativeControls(root))
            {
                var label = s.GetFirstChild<SdtProperties>()?.GetFirstChild<SdtAlias>()?.Val?.Value;
                if (!string.IsNullOrWhiteSpace(label))
                    result.TryAdd(key, label);
            }
        return result;
    }
    // Only used to stop an old template from issuing unresolved text. Never binds or renders symbols.
    static bool ContainsOldMarkers(OpenXmlElement root) => root.Descendants<Paragraph>().Any(p => OldMarkerPattern.IsMatch(
     string.Concat(ParagraphTexts(p).Select(t => t.Text))));
    public static bool HasObsoleteMarkers(byte[] bytes)
    {
        if(ExcelTemplateEngine.IsExcel(bytes))return false;
        using var ms = new MemoryStream(bytes);
        using var doc = WordprocessingDocument.Open(ms, false);
        return Roots(doc).Any(ContainsOldMarkers);
    }
    static void FillNative(OpenXmlElement root, IReadOnlyDictionary<string, string> values, OpenXmlPart part, IReadOnlyDictionary<string, byte[]>? images, Func<uint> nextId, IReadOnlyDictionary<string,string>? imageSizes=null,bool allowIncomplete=false)
    {
        foreach (var (s, key) in NativeControls(root))
        {
            if (!values.TryGetValue(key, out var val)){if(!allowIncomplete)throw new InvalidOperationException("حقل مرتبط بلا قيمة. افتح إعدادات القالب واحفظ تعريفات الحقول.");val="";}
            var run = new Run();
            var existing = s.Descendants<Run>().FirstOrDefault();
            if (existing?.RunProperties is { } rp)
                run.AppendChild((RunProperties)rp.CloneNode(true));
            if(DocumentPolicy.HandSignature("",key))val="";
            if (!DocumentPolicy.HandSignature("",key) && images != null && images.TryGetValue(key, out var image))
                run.AppendChild(MakeDrawing(part, image, nextId(), imageSizes?.GetValueOrDefault(key)));
            else
            {
                var lines = val.Replace("\r\n", "\n").Replace("\r", "\n").Split('\n');
                for (int i = 0; i < lines.Length; i++)
                {
                    if (i > 0)
                        run.AppendChild(new Break());
                    run.AppendChild(new Text(lines[i]) { Space = SpaceProcessingModeValues.Preserve });
                }
            }
            if (s is SdtRun)
            {
                s.InsertBeforeSelf(run);
                s.Remove();
            }
            else if (s is SdtBlock block)
            {
                var old = (Paragraph)block.GetFirstChild<SdtContentBlock>()!.FirstChild!;
                var p = new Paragraph();
                if (old.ParagraphProperties is { } pp)
                    p.AppendChild((ParagraphProperties)pp.CloneNode(true));
                p.AppendChild(run);
                block.InsertBeforeSelf(p);
                block.Remove();
            }
        }
    }
}
