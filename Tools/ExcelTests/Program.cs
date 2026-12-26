using HucDoc;
using System.IO.Compression;
using System.Xml.Linq;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
int total=0;
void Check(bool b,string name){if(!b)throw new Exception("FAIL "+name);Console.WriteLine("PASS "+name);total++;}
void Fails(Action a,string text){bool failed=false;try{a();}catch(ArgumentException){failed=true;}catch(InvalidOperationException){failed=true;}catch(InvalidDataException){failed=true;}Check(failed,text);}
XNamespace ns="http://schemas.openxmlformats.org/spreadsheetml/2006/main";
XDocument Xml(byte[] bytes,string path){using var zip=new ZipArchive(new MemoryStream(bytes));using var stream=zip.GetEntry(path)!.Open();return XDocument.Load(stream);}
byte[] Part(byte[] bytes,string path){using var zip=new ZipArchive(new MemoryStream(bytes));using var stream=zip.GetEntry(path)!.Open();using var m=new MemoryStream();stream.CopyTo(m);return m.ToArray();}
XElement Cell(XDocument d,string a)=>d.Descendants(ns+"c").Single(c=>(string?)c.Attribute("r")==a);
string Text(XDocument d,string a)=>Cell(d,a).Element(ns+"is")?.Value??Cell(d,a).Element(ns+"v")?.Value??"";
Dictionary<string,string> Course(string name,string mark,string credits)=>new(StringComparer.OrdinalIgnoreCase){{"COURSE_STAGE","1"},{"COURSE_SEMESTER","1"},{"COURSE_NAME_AR",name},{"COURSE_SCORE",mark},{"COURSE_CREDITS",credits}};
Check(ExcelTemplateEngine.ColumnRange("$B$17:$B$20").SequenceEqual(new[]{"B17","B18","B19","B20"}),"vertical range");
Fails(()=>ExcelTemplateEngine.ColumnRange("A1:B2"),"multi-column invalid");
Check(ExcelTemplateEngine.CellAddress(16384,1048576)=="XFD1048576","Excel max coordinate");
Check(DocumentPolicy.HandDate("signature.date.manual","F")&&DocumentPolicy.HandSignature("signer.SignatureDate","F"),"manual signing date");
foreach(var file in args)
{
    var original=File.ReadAllBytes(file);var hash=SHA256.HashData(original);ExcelTemplateEngine.CheckPackage(original);
    var sheet=Xml(original,"xl/workbook.xml").Descendants(ns+"sheet").First().Attribute("name")!.Value;
    bool complex=Xml(original,"xl/worksheets/sheet1.xml").Descendants(ns+"f").Any();
    string[] subjects=complex?new[]{"B17","B18","B19"}:new[]{"B25","B26","B27"};
    string[] marks=complex?new[]{"C17","C18","C19"}:new[]{"C25","C26","C27"};
    string[] credits=complex?new[]{"D17","D18","D19"}:new[]{"D25","D26","D27"};
    // Actual supplied complex workbook uses one mark cell and one unit cell per subject.
    var links=new List<ExcelLink>{new("Student",sheet,"A9","Name: "),new("SIGNATURE_DATE",sheet,"A11")};
    for(int i=0;i<3;i++){links.Add(new(ExcelTemplateEngine.CourseSlot("COURSE_NAME_AR","1","1",i+1),sheet,subjects[i]));links.Add(new(ExcelTemplateEngine.CourseSlot("COURSE_SCORE","1","1",i+1),sheet,marks[i]));links.Add(new(ExcelTemplateEngine.CourseSlot("COURSE_CREDITS","1","1",i+1),sheet,credits[i]));}
    links.Add(new("COURSE_SCORE.1.All.AVG",sheet,complex?"A10":"A12"));
    links.Add(new("COURSE_CREDITS.1.All.TOTAL",sheet,complex?"E10":"B20"));
    var label=complex?"complex two-sheet workbook":"single-sheet workbook";
    var bound=ExcelTemplateEngine.Bind(original,links);
    Check(ExcelTemplateEngine.Links(bound).SequenceEqual(links),label+" exact mapping round-trip");
    var values=new Dictionary<string,string>{{"Student","اسم جديد"},{"SIGNATURE_DATE","invalid electronic date"}};
    var courses=new List<Dictionary<string,string>>{Course("مادة أولى","84.5","3"),Course("مادة ثانية","91","2")};
    var result=ExcelTemplateEngine.Render(bound,values,courses,null,false);
    var before=Xml(original,"xl/worksheets/sheet1.xml");var after=Xml(result,"xl/worksheets/sheet1.xml");
    Check(Text(after,"A9")=="Name: اسم جديد",label+" selected name");
    Check(Text(after,"A11")=="",label+" handwritten date blank");
    Check(Text(after,subjects[0])=="مادة أولى"&&Text(after,subjects[1])=="مادة ثانية"&&Text(after,subjects[2])=="",label+" course names and unused slot cleared");
    Check(Text(after,marks[0])=="84.5"&&Text(after,marks[1])=="91"&&Text(after,marks[2])==""&&Cell(after,marks[0]).Attribute("t")==null,label+" numeric marks");
    Check(Text(after,credits[0])=="3"&&Text(after,credits[1])=="2",label+" credits");
    Check(Text(after,complex?"A10":"A12")=="87.1"&&Text(after,complex?"E10":"B20")=="5",label+" weighted average and total units");
    Check(before.Descendants(ns+"f").Select(e=>e.ToString()).SequenceEqual(after.Descendants(ns+"f").Select(e=>e.ToString())),label+" formulas retained");
    Check(before.Descendants(ns+"mergeCell").Select(e=>(string?)e.Attribute("ref")).SequenceEqual(after.Descendants(ns+"mergeCell").Select(e=>(string?)e.Attribute("ref"))),label+" merge layout retained");
    Check(Part(original,"xl/styles.xml").SequenceEqual(Part(result,"xl/styles.xml")),label+" styles byte-identical");
    Check(Xml(original,"xl/workbook.xml").Descendants(ns+"definedName").Where(x=>(string?)x.Attribute("name")=="_xlnm.Print_Area").Select(x=>x.ToString()).SequenceEqual(Xml(result,"xl/workbook.xml").Descendants(ns+"definedName").Where(x=>(string?)x.Attribute("name")=="_xlnm.Print_Area").Select(x=>x.ToString())),label+" print area retained");
    Fails(()=>ExcelTemplateEngine.Render(bound,values,new(){Course("a","90","2"),Course("b","80","2"),Course("c","70","2"),Course("d","60","2")},null,false),label+" no silent overflow");
    Fails(()=>ExcelTemplateEngine.Render(bound,values,new(){Course("a","","2")},null,false),label+" missing grade blocks issue");
    Check(ExcelTemplateEngine.Render(bound,values,new(),null,true).Length>0,label+" blank preview works");
    if(complex){var prohibited=ExcelTemplateEngine.Bind(original,new[]{new ExcelLink("unsafe",sheet,"F17")});Fails(()=>ExcelTemplateEngine.Render(prohibited,values,new(),null,true),label+" formula cannot be overwritten");}
    var drawing=Xml(original,"xl/drawings/drawing1.xml");
    var pics=drawing.Descendants().Where(x=>x.Name.LocalName=="pic").ToList();
    if(pics.Count>0)
    {
        var selected=pics.Last();var pictureName=selected.Descendants().First(x=>x.Name.LocalName=="cNvPr").Attribute("name")!.Value;
        var photoBound=ExcelTemplateEngine.Bind(original,new[]{new ExcelLink("Photo",sheet,"A1",Picture:pictureName)});
        var removed=ExcelTemplateEngine.Render(photoBound,new(),new(),null,true);
        Check(Xml(removed,"xl/drawings/drawing1.xml").Descendants().Count(x=>x.Name.LocalName=="pic")==pics.Count-1,label+" clears only bound picture");
        var png=Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO7Zl4QAAAAASUVORK5CYII=");
        var replaced=ExcelTemplateEngine.Render(photoBound,new(),new(),new Dictionary<string,byte[]>{{"Photo",png}},true);
        var drawingAfter=Xml(replaced,"xl/drawings/drawing1.xml");
        Check(drawingAfter.Descendants().Count(x=>x.Name.LocalName=="pic")==pics.Count,label+" preserves other pictures");
        var anchor=selected.Parent!;var newAnchor=drawingAfter.Descendants().First(x=>x.Name.LocalName=="cNvPr"&&(string?)x.Attribute("name")==pictureName).Ancestors().First(x=>x.Name.LocalName=="pic").Parent!;
        Check(anchor.Elements().Where(x=>x.Name.LocalName=="from"||x.Name.LocalName=="to").Select(x=>x.ToString()).SequenceEqual(newAnchor.Elements().Where(x=>x.Name.LocalName=="from"||x.Name.LocalName=="to").Select(x=>x.ToString())),label+" picture layout kept");
    }
    Check(SHA256.HashData(File.ReadAllBytes(file)).SequenceEqual(hash),label+" original untouched");
}
Console.WriteLine($"{total} Excel engine checks passed.");
namespace HucDoc
{
    // Portable contract shim: the WPF Documents class uses these exact course keys.
    public static class Documents {public static readonly string[] CourseTokens={"COURSE_YEAR","COURSE_STAGE","COURSE_SEMESTER","COURSE_CODE","COURSE_NAME_AR","COURSE_NAME_EN","COURSE_CREDITS","COURSE_SCORE","COURSE_GRADE_AR","COURSE_GRADE_EN","COURSE_ROUND","COURSE_STATUS","COURSE_REMARKS"};public static bool CourseToken(string name)=>CourseTokens.Contains(name.Split('.')[0],StringComparer.OrdinalIgnoreCase);}
    // WPF bitmap decoder cannot run on Linux. These tests exercise package relationships with a known PNG, not image decoding.
    public static class ImageValue {public static string Validate(byte[] data)=>data.Length>8&&data[0]==137&&data[1]==80&&data[2]==78&&data[3]==71?"image/png":throw new NotSupportedException("Windows imaging test required");}
}
