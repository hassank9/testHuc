using System.IO;
using System.Text.RegularExpressions;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
namespace HucDoc;

public sealed record WordParagraph(int Index, string Location, string Text, bool Editable)
{
    public string Caption => $"{Location} • {Index + 1} — " + (Text.Length == 0 ? "(فقرة فارغة)" : Text.Length > 95 ? Text[..95] + "…" : Text);
}
public static partial class Documents
{
    static IEnumerable<(string Location, Paragraph Paragraph)> BindingParagraphs(WordprocessingDocument doc)
    {
        foreach (var (part, root) in Parts(doc).OrderBy(x => x.Part.Uri.ToString(), StringComparer.Ordinal))
        {
            string location = part is HeaderPart ? "رأس الصفحة" : part is FooterPart ? "تذييل الصفحة" : part is FootnotesPart ? "هامش" : part is EndnotesPart ? "هامش ختامي" : "المستند";
            foreach (var p in root.Descendants<Paragraph>())
                yield return (p.Ancestors<TableCell>().Any() ? location + " / خلية جدول" : location, p);
        }
    }
    static bool CanBind(Paragraph p)
    {
        // Keep XML boundaries safe: do not directly modify a paragraph containing fields,
        // tabs, explicit line/page breaks, drawings, or nested paragraphs.
        return !p.Descendants<FieldChar>().Any() && !p.Descendants<FieldCode>().Any() && !p.Descendants<SimpleField>().Any()
         && !p.Descendants<TabChar>().Any() && !p.Descendants<Break>().Any() && !p.Descendants<Drawing>().Any() && !p.Descendants<Paragraph>().Any()
         && !p.Descendants<DeletedRun>().Any() && !p.Descendants<InsertedRun>().Any();
    }
    public static List<WordParagraph> ReadParagraphs(byte[] content)
    {
        using var ms = new MemoryStream(content);
        using var doc = WordprocessingDocument.Open(ms, false);
        return BindingParagraphs(doc).Select((x, i) => new WordParagraph(i, x.Location, Joined(x.Paragraph), CanBind(x.Paragraph))).ToList();
    }
}
