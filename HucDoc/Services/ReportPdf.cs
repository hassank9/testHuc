using System.IO;
using Microsoft.Win32;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
namespace HucDoc;
public static class ReportPdf
{
    public static void Export(string title, string[] headers, IEnumerable<string[]> rows)
    {
        var save = new SaveFileDialog { Filter = "PDF|*.pdf", FileName = "HucDoc_report.pdf" };
        if (save.ShowDialog() != true)
            return;
        string dir = Path.Combine(Path.GetTempPath(), "HucDoc_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, "report.docx");
        try
        {
            using (var doc = WordprocessingDocument.Create(path, DocumentFormat.OpenXml.WordprocessingDocumentType.Document))
            {
                var part = doc.AddMainDocumentPart();
                var body = new Body(new Paragraph(new ParagraphProperties(new BiDi()), new Run(new Text(title))));
                var table = new Table(new TableProperties(new TableStyle { Val = "TableGrid" }, new BiDiVisual()));
                foreach (var cells in new[] { headers }.Concat(rows))
                {
                    var row = new TableRow();
                    foreach (var cell in cells)
                        row.Append(new TableCell(new Paragraph(new Run(new Text(cell ?? "")))));
                    table.Append(row);
                }
                body.Append(table);
                part.Document = new Document(body);
                part.Document.Save();
            }
            Documents.WordPdf(path, save.FileName);
            Ui.Info("تم تصدير PDF.");
        }
        finally { try { Directory.Delete(dir, true); } catch { } }
    }
}
