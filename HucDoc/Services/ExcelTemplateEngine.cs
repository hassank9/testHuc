using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using System.Text.Json;
namespace HucDoc;

// Excel's own named ranges store invisible links. The package is changed only in
// bound cells, names, calculated-cache settings and explicitly selected photos.
public sealed record ExcelLink(string Token,string Sheet,string Address,string Prefix="",string Suffix="",string Picture="");
public static class ExcelTemplateEngine
{
    static readonly XNamespace S="http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    static readonly XNamespace R="http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    static readonly XNamespace P="http://schemas.openxmlformats.org/package/2006/relationships";
    static readonly XNamespace Xdr="http://schemas.openxmlformats.org/drawingml/2006/spreadsheetDrawing";
    static readonly XNamespace A="http://schemas.openxmlformats.org/drawingml/2006/main";
    static readonly XNamespace Ct="http://schemas.openxmlformats.org/package/2006/content-types";
    const string Marker="_HucDoc_";
    static XDocument Xml(ZipArchive z,string path){using var s=(z.GetEntry(path)??throw new InvalidDataException("جزء Excel مفقود: "+path)).Open();return XDocument.Load(s,LoadOptions.PreserveWhitespace);}
    static void Put(ZipArchive z,string path,XDocument xml){z.GetEntry(path)?.Delete();using var stream=z.CreateEntry(path).Open();xml.Save(stream,SaveOptions.DisableFormatting);}
    static void Put(ZipArchive z,string path,byte[] bytes){z.GetEntry(path)?.Delete();using var stream=z.CreateEntry(path).Open();stream.Write(bytes);}
    static string RelFile(string part){int n=part.LastIndexOf('/');return part[..(n+1)]+"_rels/"+part[(n+1)..]+".rels";}
    static string Target(string part,string target)
    {
        if(target.StartsWith('/'))return target.TrimStart('/');
        var stack=new List<string>(part.Split('/').SkipLast(1));
        foreach(string x in target.Split('/')){if(x==".."){if(stack.Count==0)throw new InvalidDataException("مسار Excel غير صالح");stack.RemoveAt(stack.Count-1);}else if(x!="."&&x!="")stack.Add(x);}
        return string.Join("/",stack);
    }
    static string Related(ZipArchive z,string part,string id)
    {
        var rel=Xml(z,RelFile(part)).Root!.Elements(P+"Relationship").SingleOrDefault(e=>(string?)e.Attribute("Id")==id);
        if(rel==null||(string?)rel.Attribute("TargetMode")=="External")throw new InvalidDataException("ارتباط Excel غير صالح");
        return Target(part,(string?)rel.Attribute("Target")??"");
    }
    public static bool IsExcel(byte[] bytes){using var ms=new MemoryStream(bytes);using var z=new ZipArchive(ms,ZipArchiveMode.Read);return z.GetEntry("xl/workbook.xml")!=null;}
    public static string Extension(byte[] bytes)=>IsExcel(bytes)?".xlsx":".docx";
    public static string AppLabel(byte[] bytes)=>IsExcel(bytes)?"Excel":"Word";
    public static void CheckPackage(byte[] bytes)
    {
        using var ms=new MemoryStream(bytes);using var z=new ZipArchive(ms,ZipArchiveMode.Read);
        if(z.GetEntry("xl/workbook.xml")==null||z.Entries.Any(x=>x.FullName.Contains("vbaProject",StringComparison.OrdinalIgnoreCase)))throw new InvalidDataException("استخدم مصنف XLSX دون وحدات ماكرو.");
        if(z.Entries.Sum(x=>x.Length)>300_000_000)throw new InvalidDataException("حجم المصنف بعد فك الضغط كبير جداً.");
        var wb=Xml(z,"xl/workbook.xml");if(!wb.Root!.Descendants(S+"sheet").Any())throw new InvalidDataException("لا توجد أوراق عمل.");
        if(z.Entries.Any(x=>x.FullName.StartsWith("xl/externalLinks/",StringComparison.OrdinalIgnoreCase)))throw new InvalidDataException("احذف الارتباطات بمصنفات خارجية قبل استيراد القالب.");
    }
    static (int Column,int Row) Coordinate(string input)
    {
        var m=Regex.Match(input.Replace("$","").ToUpperInvariant(),@"^([A-Z]{1,3})([1-9][0-9]{0,6})$");
        if(!m.Success)throw new ArgumentException("عنوان خلية غير صالح: "+input);
        int c=0;foreach(char x in m.Groups[1].Value)c=c*26+x-'A'+1;
        int r=int.Parse(m.Groups[2].Value,CultureInfo.InvariantCulture);
        if(c>16384||r>1048576)throw new ArgumentException("عنوان خارج مساحة Excel.");
        return(c,r);
    }
    public static string CellAddress(int column,int row)
    {
        if(column<1||column>16384||row<1||row>1048576)throw new ArgumentException("عنوان خارج مساحة Excel.");
        string p="";for(int n=column;n>0;n=(n-1)/26)p=(char)('A'+(n-1)%26)+p;
        return p+row.ToString(CultureInfo.InvariantCulture);
    }
    public static string[] ColumnRange(string address)
    {
        var p=address.Split(':');if(p.Length>2)throw new ArgumentException("حدد خلية أو نطاقاً عمودياً واحداً.");
        var a=Coordinate(p[0]);var b=Coordinate(p[^1]);if(a.Column!=b.Column||b.Row<a.Row||b.Row-a.Row>199)throw new ArgumentException("حدد عموداً واحداً من 1 إلى 200 خلية.");
        return Enumerable.Range(a.Row,b.Row-a.Row+1).Select(r=>CellAddress(a.Column,r)).ToArray();
    }
    static string SheetReference(ExcelLink b)
    {
        var c=Coordinate(b.Address);string address=CellAddress(c.Column,c.Row);
        var m=Regex.Match(address,@"^([A-Z]+)([0-9]+)$");
        return "'"+b.Sheet.Replace("'","''")+"'!$"+m.Groups[1].Value+"$"+m.Groups[2].Value;
    }
    static string SheetPart(ZipArchive z,XDocument workbook,string sheet)
    {
        var el=workbook.Root!.Descendants(S+"sheet").SingleOrDefault(x=>string.Equals((string?)x.Attribute("name"),sheet,StringComparison.OrdinalIgnoreCase))??throw new InvalidDataException("ورقة مفقودة: "+sheet);
        return Related(z,"xl/workbook.xml",(string?)el.Attribute(R+"id")??"");
    }
    public static List<ExcelLink> Links(byte[] bytes)
    {
        using var ms=new MemoryStream(bytes);using var z=new ZipArchive(ms,ZipArchiveMode.Read);
        var workbook=Xml(z,"xl/workbook.xml");var links=new List<ExcelLink>();
        foreach(var item in workbook.Root!.Descendants(S+"definedName").Where(x=>((string?)x.Attribute("name"))?.StartsWith(Marker,StringComparison.OrdinalIgnoreCase)==true))
        {
            var data=(string?)item.Attribute("comment")??"";
            var link=JsonSerializer.Deserialize<ExcelLink>(data)??throw new InvalidDataException("رابط Excel تالف.");
            // Resolve the current Excel address from the defined name (supports renaming/moving cells).
            var reference=item.Value;int bang=reference.LastIndexOf('!');if(bang<=0)throw new InvalidDataException("أعيد تسمية أو حذف خلية مرتبطة.");
            var sheet=reference[..bang].TrimStart('=');if(sheet.StartsWith("'")&&sheet.EndsWith("'"))sheet=sheet[1..^1].Replace("''","'");
            var c=Coordinate(reference[(bang+1)..]);
            links.Add(link with{Sheet=sheet,Address=CellAddress(c.Column,c.Row)});
        }
        return links;
    }
    public static byte[] Bind(byte[] master,IReadOnlyList<ExcelLink> links)
    {
        CheckPackage(master);using var ms=new MemoryStream();ms.Write(master);ms.Position=0;
        using(var z=new ZipArchive(ms,ZipArchiveMode.Update))
        {
            var wb=Xml(z,"xl/workbook.xml");var names=wb.Root!.Element(S+"definedNames");
            if(names==null){names=new XElement(S+"definedNames");var before=wb.Root.Elements().FirstOrDefault(x=>new[]{"calcPr","oleSize","customWorkbookViews","pivotCaches","smartTagPr","smartTagTypes","webPublishing","fileRecoveryPr","webPublishObjects","extLst"}.Contains(x.Name.LocalName));if(before==null)wb.Root.Add(names);else before.AddBeforeSelf(names);}
            foreach(var n in names.Elements(S+"definedName").Where(x=>((string?)x.Attribute("name"))?.StartsWith(Marker,StringComparison.OrdinalIgnoreCase)==true).ToArray())n.Remove();
            int i=0;var targets=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach(var b in links)
            {
                SheetPart(z,wb,b.Sheet);var address=SheetReference(b);
                if(!targets.Add(b.Picture!=""?b.Sheet+"!PIC:"+b.Picture:address))throw new InvalidDataException("يوجد ربطان لنفس الموضع: "+address);
                var comment=JsonSerializer.Serialize(b,new JsonSerializerOptions{Encoder=System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping});
                if(comment.Length>255)throw new ArgumentException("اختصر النص الثابت حول الحقل (الربط لا يتجاوز 255 محرفاً).");
                names.Add(new XElement(S+"definedName",new XAttribute("name",Marker+(++i)),new XAttribute("comment",comment),new XAttribute("hidden","1"),address));
            }
            Put(z,"xl/workbook.xml",wb);
        }
        return ms.ToArray();
    }
    public static bool CourseLink(string token)=>Documents.CourseToken(token);
    public static string CourseSlot(string key,string stage,string semester,int index)
    {
        if(!Documents.CourseTokens.Contains(key,StringComparer.OrdinalIgnoreCase)||!Regex.IsMatch(stage,@"^[\p{L}\p{N}_ -]{1,30}$")||!Regex.IsMatch(semester,@"^[\p{L}\p{N}_ -]{1,30}$")||index<1||index>200)throw new ArgumentException("حدد المرحلة والفصل وموضع المادة.");
        return key+"."+stage+"."+semester+"."+index;
    }
    static string GroupKey(string? value)=>string.IsNullOrWhiteSpace(value)?"0":string.Concat(value.Trim().Select(ch=>ch is >= '\u0660' and <= '\u0669'?(char)('0'+ch-'\u0660'):ch is >= '\u06F0' and <= '\u06F9'?(char)('0'+ch-'\u06F0'):ch));
    static bool SameGroup(string? value,string? selection)=>string.Equals(GroupKey(value),GroupKey(selection),StringComparison.OrdinalIgnoreCase);
    static List<Dictionary<string,string>> CourseGroup(List<Dictionary<string,string>> courses,string stage,string semester)=>courses.Where(c=>SameGroup(c.GetValueOrDefault("COURSE_STAGE"),stage)&&(semester=="All"||SameGroup(c.GetValueOrDefault("COURSE_SEMESTER"),semester))).ToList();
    static string CourseValue(string token,List<Dictionary<string,string>> courses)
    {
        var p=token.Split('.');if(p.Length!=4)throw new InvalidDataException("موضع درجة Excel غير صالح: "+token);
        var group=CourseGroup(courses,p[1],p[2]);if(int.TryParse(p[3],out int n)&&n>=1)return n<=group.Count?group[n-1].GetValueOrDefault(p[0])??"":"";
        if(group.Count==0)return "";
        decimal? Read(Dictionary<string,string> c,string key)=>decimal.TryParse(c.GetValueOrDefault(key),NumberStyles.Number,CultureInfo.InvariantCulture,out decimal v)?v:null;
        var credits=group.Sum(c=>Read(c,"COURSE_CREDITS")??0);
        bool complete=group.All(c=>Read(c,"COURSE_SCORE").HasValue&&Read(c,"COURSE_CREDITS").HasValue);
        var weighted=group.Sum(c=>(Read(c,"COURSE_SCORE")??0)*(Read(c,"COURSE_CREDITS")??0));
        decimal? result=p[3] switch{"TOTAL" when p[0]=="COURSE_CREDITS"=>group.All(c=>Read(c,"COURSE_CREDITS").HasValue)?credits:null,"WEIGHTED" when p[0]=="COURSE_SCORE"&&complete=>weighted,"AVG" when p[0]=="COURSE_SCORE"&&complete&&credits>0=>weighted/credits,"COUNT"=>group.Count,_=>null};
        return result?.ToString("0.######",CultureInfo.InvariantCulture)??"";
    }
    static XElement Cell(XDocument worksheet,string address)
    {
        var pos=Coordinate(address);
        // Only the upper-left cell of a merged region owns its value.
        foreach(var merge in worksheet.Descendants(S+"mergeCell"))
        {
            var range=((string?)merge.Attribute("ref")??"").Split(':');if(range.Length!=2)continue;
            var a=Coordinate(range[0]);var b=Coordinate(range[1]);
            if(pos.Column>=a.Column&&pos.Column<=b.Column&&pos.Row>=a.Row&&pos.Row<=b.Row&&pos!=a)throw new InvalidDataException("حدد الخلية العليا اليسرى في الدمج: "+range[0]);
        }
        var sheet=worksheet.Root!.Element(S+"sheetData")??throw new InvalidDataException("ورقة Excel غير صالحة.");
        var row=sheet.Elements(S+"row").FirstOrDefault(x=>(int?)x.Attribute("r")==pos.Row);
        if(row==null){row=new XElement(S+"row",new XAttribute("r",pos.Row));var after=sheet.Elements(S+"row").FirstOrDefault(x=>(int?)x.Attribute("r")>pos.Row);if(after!=null)after.AddBeforeSelf(row);else sheet.Add(row);}
        var cell=row.Elements(S+"c").FirstOrDefault(x=>string.Equals((string?)x.Attribute("r"),address,StringComparison.OrdinalIgnoreCase));
        if(cell==null){cell=new XElement(S+"c",new XAttribute("r",address));var after=row.Elements(S+"c").FirstOrDefault(x=>Coordinate((string?)x.Attribute("r")??"A1").Column>pos.Column);if(after!=null)after.AddBeforeSelf(cell);else row.Add(cell);}
        if(cell.Element(S+"f")!=null)throw new InvalidDataException("لا تربط خلية تحتوي معادلة: "+address+"؛ اربط مدخلات المعادلة.");
        return cell;
    }
    static void Value(XElement cell,string raw,string token,bool numeric)
    {
        cell.Elements().Where(e=>e.Name==S+"v"||e.Name==S+"is").Remove();cell.SetAttributeValue("t",null);
        if(raw=="")return;
        if(numeric&&decimal.TryParse(raw,NumberStyles.Number,CultureInfo.InvariantCulture,out var n))cell.Add(new XElement(S+"v",n.ToString(CultureInfo.InvariantCulture)));
        else{cell.SetAttributeValue("t","inlineStr");cell.Add(new XElement(S+"is",new XElement(S+"t",new XAttribute(XNamespace.Xml+"space","preserve"),raw)));}
    }
    static void Picture(ZipArchive z,string sheetPart,XDocument sheet,ExcelLink link,byte[]? image)
    {
        var dr=sheet.Root!.Element(S+"drawing")??throw new InvalidDataException("حدد صورة نموذجية داخل Excel قبل ربط الصورة الشخصية.");
        string part=Related(z,sheetPart,(string?)dr.Attribute(R+"id")??"");var drawing=Xml(z,part);
        var pic=drawing.Descendants(Xdr+"pic").SingleOrDefault(p=>string.Equals((string?)p.Descendants(Xdr+"cNvPr").FirstOrDefault()?.Attribute("name"),link.Picture,StringComparison.Ordinal));
        if(pic==null)throw new InvalidDataException("الصورة النموذجية لم تعد موجودة: "+link.Picture);
        var blip=pic.Descendants(A+"blip").Single();var old=(string?)blip.Attribute(R+"embed")??throw new InvalidDataException("الصورة ليست مضمّنة.");
        var relPath=RelFile(part);var rels=Xml(z,relPath);
        if(image==null){var parent=pic.Parent!;if(parent.Name==Xdr+"twoCellAnchor"||parent.Name==Xdr+"oneCellAnchor"||parent.Name==Xdr+"absoluteAnchor")parent.Remove();else pic.Remove();}
        else
        {
            // Keep the framing, position and cropping of the picture chosen by the user.
            string mime=ImageValue.Validate(image);string ext=mime switch{"image/png"=>"png","image/jpeg"=>"jpg","image/bmp"=>"bmp","image/gif"=>"gif",_=>throw new ArgumentException("صيغة الصورة غير مدعومة في Excel.")};
            string id="rIdHuc"+Guid.NewGuid().ToString("N"),media="xl/media/HucDoc_"+Guid.NewGuid().ToString("N")+"."+ext;
            Put(z,media,image);rels.Root!.Add(new XElement(P+"Relationship",new XAttribute("Id",id),new XAttribute("Type",R.NamespaceName+"/image"),new XAttribute("Target","../media/"+Path.GetFileName(media))));
            blip.SetAttributeValue(R+"embed",id);
            var types=Xml(z,"[Content_Types].xml");if(!types.Root!.Elements(Ct+"Default").Any(x=>string.Equals((string?)x.Attribute("Extension"),ext,StringComparison.OrdinalIgnoreCase))){types.Root.Add(new XElement(Ct+"Default",new XAttribute("Extension",ext),new XAttribute("ContentType",mime)));Put(z,"[Content_Types].xml",types);}
        }
        if(!drawing.Descendants(A+"blip").Any(x=>(string?)x.Attribute(R+"embed")==old))
        {
            var rel=rels.Root!.Elements(P+"Relationship").SingleOrDefault(x=>(string?)x.Attribute("Id")==old);string? oldPart=rel==null?null:Target(part,(string?)rel.Attribute("Target")??"");rel?.Remove();
            // Remove the old personal-image bytes if no package relationship still refers to them.
            Put(z,relPath,rels);
            if(oldPart!=null&&!z.Entries.Where(e=>e.FullName.EndsWith(".rels",StringComparison.OrdinalIgnoreCase)).Any(e=>{var x=Xml(z,e.FullName);return x.Root!.Elements(P+"Relationship").Any(r=>((string?)r.Attribute("Target"))?.EndsWith("/"+Path.GetFileName(oldPart),StringComparison.OrdinalIgnoreCase)==true);}))z.GetEntry(oldPart)?.Delete();
        }
        else Put(z,relPath,rels);
        Put(z,part,drawing);
    }
    public static byte[] Render(byte[] master,Dictionary<string,string> values,List<Dictionary<string,string>> courses,IReadOnlyDictionary<string,byte[]>? images,bool preview)
    {
        var links=Links(master);if(links.Count==0)throw new InvalidOperationException("اربط خلايا Excel قبل الإصدار.");
        var courseLinks=links.Where(x=>CourseLink(x.Token)).ToList();
        var detailLinks=courseLinks.Where(x=>x.Token.Split('.') is var p&&p.Length==4&&int.TryParse(p[3],out _)).ToList();
        if(!preview&&courseLinks.Count>0)
        {
            if(courses.Count==0)throw new ArgumentException("لا توجد مواد للطالب.");
            foreach(var g in detailLinks.GroupBy(x=>string.Join(".",x.Token.Split('.').Take(3)),StringComparer.OrdinalIgnoreCase)){
                var p=g.Key.Split('.');if(p.Length!=3)throw new InvalidDataException("ربط درجات غير صالح.");
                var slots=g.Select(x=>int.Parse(x.Token.Split('.')[3],CultureInfo.InvariantCulture)).Distinct().OrderBy(x=>x).ToArray();
                var count=CourseGroup(courses,p[1],p[2]).Count;
                if(count>slots.Length||!Enumerable.Range(1,Math.Max(count,slots.Length)).SequenceEqual(slots))throw new InvalidOperationException("نطاق الدرجات لا يكفي أو فيه فجوات: المرحلة "+p[1]+"، الفصل "+p[2]+".");
            }
            foreach(var c in courses){var stage=c.GetValueOrDefault("COURSE_STAGE");var sem=c.GetValueOrDefault("COURSE_SEMESTER");if(detailLinks.Count>0&&!detailLinks.Any(x=>x.Token.Split('.') is var p&&p.Length==4&&SameGroup(stage,p[1])&&SameGroup(sem,p[2])))throw new InvalidOperationException("لم تُربط خلايا المرحلة "+stage+" والفصل "+sem+".");}
        }
        using var ms=new MemoryStream();ms.Write(master);ms.Position=0;
        using(var z=new ZipArchive(ms,ZipArchiveMode.Update))
        {
            var wb=Xml(z,"xl/workbook.xml");
            foreach(var group in links.GroupBy(x=>x.Sheet,StringComparer.OrdinalIgnoreCase))
            {
                string part=SheetPart(z,wb,group.Key);var sheet=Xml(z,part);
                foreach(var b in group)
                {
                    if(b.Picture!=""){Picture(z,part,sheet,b,images!=null&&images.TryGetValue(b.Token,out var bytes)?bytes:null);continue;}
                    if(images!=null&&images.ContainsKey(b.Token))throw new InvalidOperationException("اربط الصورة بتحديد الصورة النموذجية، وليس خلية نصية.");
                    string raw=CourseLink(b.Token)?CourseValue(b.Token,courses):values.GetValueOrDefault(b.Token)??"";
                    if(DocumentPolicy.HandSignature("",b.Token))raw="";
                    var cell=Cell(sheet,b.Address);
                    string type=b.Token.Split('.')[0];
                    if(!preview&&type=="COURSE_SCORE"&&raw=="")
                    {var pos=b.Token.Split('.');if(!int.TryParse(pos[3],out int slot)||slot<=CourseGroup(courses,pos[1],pos[2]).Count)throw new InvalidOperationException("درجة غير مدخلة في المرحلة "+pos[1]+"، الفصل "+pos[2]+"، المادة "+pos[3]+".");}
                    bool numeric=b.Prefix==""&&b.Suffix==""&&(type is "COURSE_SCORE" or "COURSE_CREDITS"||((string?)cell.Attribute("t") is null or "n"));
                    if(raw.Length>1&&raw[0]=='0'&&char.IsDigit(raw[1])&&type!="COURSE_SCORE"&&type!="COURSE_CREDITS")numeric=false;
                    Value(cell,b.Prefix+raw+b.Suffix,b.Token,numeric);
                }
                Put(z,part,sheet);
            }
            // Recalculate existing formula totals in Excel without replacing their formulas.
            var calc=wb.Root!.Element(S+"calcPr");if(calc==null){calc=new XElement(S+"calcPr");var before=wb.Root.Elements().FirstOrDefault(x=>new[]{"oleSize","customWorkbookViews","pivotCaches","smartTagPr","smartTagTypes","webPublishing","fileRecoveryPr","webPublishObjects","extLst"}.Contains(x.Name.LocalName));if(before==null)wb.Root.Add(calc);else before.AddBeforeSelf(calc);}
            calc.SetAttributeValue("calcMode","auto");calc.SetAttributeValue("fullCalcOnLoad","1");calc.SetAttributeValue("forceFullCalc","1");
            // Issued workbooks must not contain cached data from old sample grades.
            foreach(var path in z.Entries.Where(x=>Regex.IsMatch(x.FullName,@"^xl/worksheets/[^/]+\.xml$")).Select(x=>x.FullName).ToList()){var sheet=Xml(z,path);bool changed=false;foreach(var c in sheet.Descendants(S+"c").Where(c=>c.Element(S+"f")!=null)){c.Element(S+"v")?.Remove();changed=true;}if(changed)Put(z,path,sheet);}
            if(z.GetEntry("xl/sharedStrings.xml")!=null)
            {
                var used=new HashSet<int>();
                foreach(var path in z.Entries.Where(x=>Regex.IsMatch(x.FullName,@"^xl/worksheets/[^/]+\.xml$")).Select(x=>x.FullName).ToList())
                    foreach(var c in Xml(z,path).Descendants(S+"c").Where(c=>(string?)c.Attribute("t")=="s"))
                        if(int.TryParse(c.Element(S+"v")?.Value,out int idx))used.Add(idx);
                var strings=Xml(z,"xl/sharedStrings.xml");int i=0;
                foreach(var item in strings.Root!.Elements(S+"si")){if(!used.Contains(i))item.ReplaceNodes(new XElement(S+"t",""));i++;}
                strings.Root.SetAttributeValue("count",null);strings.Root.SetAttributeValue("uniqueCount",null);Put(z,"xl/sharedStrings.xml",strings);
            }
            Put(z,"xl/workbook.xml",wb);
        }
        return ms.ToArray();
    }
}
