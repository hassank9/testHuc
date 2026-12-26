using System.IO;
using System.Globalization;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
namespace HucDoc;
public static class ExcelFiles
{
    public static (string[] Headers, List<string[]> Rows) Read(string path)
    {
        if (new FileInfo(path).Length > 50 * 1024 * 1024)
            throw new ArgumentException("الحد الأعلى 50 MB.");
        using var doc = SpreadsheetDocument.Open(path, false);
        var wb = doc.WorkbookPart ?? throw new InvalidDataException("مصنف غير صالح.");
        var sheet = wb.Workbook.Sheets?.Elements<Sheet>().FirstOrDefault() ?? throw new InvalidDataException("لا توجد أوراق.");
        var part = (WorksheetPart)wb.GetPartById(sheet.Id!.Value!);
        var shared = wb.SharedStringTablePart?.SharedStringTable.Elements<SharedStringItem>().Select(x => x.InnerText).ToArray() ?? Array.Empty<string>();
        static int Index(string address)
        {
            int n = 0;
            foreach (char ch in address)
            {
                if (ch < 'A' || ch > 'Z')
                    break;
                n = n * 26 + ch - 'A' + 1;
            }
            return n - 1;
        }
        var rows = new List<Dictionary<int, string>>();
        int width = 0;
        foreach (var row in part.Worksheet.Descendants<Row>())
        {
            var values = new Dictionary<int, string>();
            int current = 0;
            foreach (var cell in row.Elements<Cell>())
            {
                int i = cell.CellReference == null ? current : Index(cell.CellReference.Value ?? "");
                current = i + 1;
                if (i < 0 || i >= 400)
                    throw new InvalidDataException("يدعم الاستيراد أول 400 عمود.");
                string value = cell.CellValue?.Text ?? cell.InlineString?.InnerText ?? "";
                if (cell.DataType?.Value == CellValues.SharedString && int.TryParse(value, out int k) && k >= 0 && k < shared.Length)
                    value = shared[k];
                values[i] = value;
                width = Math.Max(width, i + 1);
            }
            if (values.Values.Any(v => v.Trim() != ""))
                rows.Add(values);
            if (rows.Count > 50001)
                throw new InvalidDataException("الحد الأعلى 50,000 صف في دفعة واحدة.");
        }
        if (rows.Count == 0 || width == 0)
            throw new InvalidDataException("ورقة Excel فارغة.");
        string[] convert(Dictionary<int, string> r) => Enumerable.Range(0, width).Select(i => r.GetValueOrDefault(i) ?? "").ToArray();
        return (convert(rows[0]), rows.Skip(1).Select(convert).ToList());
    }
    public static void Write(string path, string[] headers, IEnumerable<string[]> rows)
    {
        using var doc = SpreadsheetDocument.Create(path, SpreadsheetDocumentType.Workbook);
        var workbook = doc.AddWorkbookPart();
        workbook.Workbook = new Workbook();
        var part = workbook.AddNewPart<WorksheetPart>();
        var data = new SheetData();
        part.Worksheet = new Worksheet(data);
        var sheets = workbook.Workbook.AppendChild(new Sheets());
        sheets.Append(new Sheet { Id = workbook.GetIdOfPart(part), SheetId = 1, Name = "HucDoc" });
        foreach (var row in new[] { headers }.Concat(rows))
        {
            var r = new Row();
            foreach (var value in row)
                r.Append(new Cell { DataType = CellValues.InlineString, InlineString = new InlineString(new Text(value ?? "") { Space = SpaceProcessingModeValues.Preserve }) });
            data.Append(r);
        }
        part.Worksheet.Save();
        workbook.Workbook.Save();
    }
}
