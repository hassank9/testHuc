using System.IO;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using HucDoc;
static void Assert(bool test,string detail) {if(!test)throw new Exception("FAIL: "+detail);Console.WriteLine("PASS: "+detail);}
static SdtRun Field(string key,string sample,bool bold=false)
{
 var r=new Run();if(bold)r.AppendChild(new RunProperties(new Bold()));r.AppendChild(new Text(sample));
 return new SdtRun(new SdtProperties(new Tag{Val=Documents.WordTag(key)}),new SdtContentRun(r));
}
using var ms=new MemoryStream();
using(var doc=WordprocessingDocument.Create(ms,DocumentFormat.OpenXml.WordprocessingDocumentType.Document))
{
 var part=doc.AddMainDocumentPart();
 var header=part.AddNewPart<HeaderPart>();header.Header=new Header(new Paragraph(Field("STUDENT_NAME_AR","Header sample")));header.Header.Save();
 part.Document=new Document(new Body(
  new Paragraph(new Run(new Text("Name: ")),Field("STUDENT_NAME_AR","Sample Name",true),new Run(new Text(" / ")),Field("STUDENT_NAME_AR","Other Name")),
  new Table(new TableRow(new TableCell(new Paragraph(Field("COURSE_NAME_AR","Sample course"))))),
  new SectionProperties(new HeaderReference{Id=part.GetIdOfPart(header),Type=HeaderFooterValues.Default})));
 part.Document.Save();
}
byte[] template=ms.ToArray();
Assert(Documents.InspectBindings(template)["STUDENT_NAME_AR"].Native==3,"repeated native locations including header");
Assert(!Documents.HasObsoleteMarkers(template),"no text placeholders");
var bytes=Documents.Render(template,new(StringComparer.OrdinalIgnoreCase){{"STUDENT_NAME_AR","طالب تجريبي"}},new(){new(StringComparer.OrdinalIgnoreCase){{"COURSE_NAME_AR","الرياضيات"}},new(StringComparer.OrdinalIgnoreCase){{"COURSE_NAME_AR","البرمجة"}}});
using var rendered=WordprocessingDocument.Open(new MemoryStream(bytes),false);
var body=rendered.MainDocumentPart!.Document.Body!;
Assert(body.InnerText.Contains("Name: طالب تجريبي / طالب تجريبي"),"native selections filled and surrounding text retained");
Assert(body.Descendants<Run>().Any(r=>r.InnerText=="طالب تجريبي"&&r.RunProperties?.Bold!=null),"selected formatting retained");
Assert(body.Descendants<TableRow>().Count()==2,"transcript row repeated twice");
Assert(!body.Descendants<SdtRun>().Any(),"issued copy has no native field wrappers");
Assert(rendered.MainDocumentPart.HeaderParts.Single().Header.InnerText=="طالب تجريبي","header filled");
Assert(Documents.InspectBindings(template)["STUDENT_NAME_AR"].Native==3,"master left unchanged");
var password=Passwords.Create("ExampleTestPassword-123");
Assert(Passwords.Verify("ExampleTestPassword-123",password.Hash,password.Salt),"correct password");
Assert(!Passwords.Verify("wrong",password.Hash,password.Salt),"invalid password rejected");
var num=Arithmetic.Calculate("([A]+[B])/2",k=>k=="A"?"80":"92");
Assert(num=="86","safe arithmetic expression");
var resultValues=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase){{"A","80"},{"B","92"}};
var definitions=new List<Definition>{Definition.New("A"),Definition.New("B"),Definition.New("Result") with{DataType="calculated",Expression="([A]+[B])/2"},Definition.New("Copy") with{SourceKey="linked",LinkedToken="Result"},Definition.New("Condition") with{DataType="conditional",LinkedToken="Copy",Expression="86|Pass|Review"}};
DynamicVariables.Evaluate(definitions,resultValues);
Assert(resultValues["Copy"]=="86"&&resultValues["Condition"]=="Pass","dynamic linked/conditional fields");
string xlsx=Path.Combine(Path.GetTempPath(),"HucDocTest_"+Guid.NewGuid().ToString("N")+".xlsx");
try{ExcelFiles.Write(xlsx,new[]{"StudentNo","NameAr"},new[]{new[]{"DEMO","طالب تجريبي"}});var book=ExcelFiles.Read(xlsx);Assert(book.Rows.Count==1&&book.Rows[0][1]=="طالب تجريبي","Excel round-trip");}finally{File.Delete(xlsx);}
using var imageTemplate=new MemoryStream();
using(var doc=WordprocessingDocument.Create(imageTemplate,DocumentFormat.OpenXml.WordprocessingDocumentType.Document)){
 var part=doc.AddMainDocumentPart();part.Document=new Document(new Body(new Paragraph(new Run(new Text("Photo: ")),Field("Photo","Sample photo"))));part.Document.Save();
}
var png=Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAgAAAADCAIAAAAhqtkfAAAAFElEQVR4nGOUi5rGgA0wYRXFJwEATbIBFItegQwAAAAASUVORK5CYII=");
var imageOut=Documents.Render(imageTemplate.ToArray(),new(StringComparer.OrdinalIgnoreCase){{"Photo",""}},new(),new Dictionary<string,byte[]>(StringComparer.OrdinalIgnoreCase){{"Photo",png}});
using(var doc=WordprocessingDocument.Open(new MemoryStream(imageOut),false)){
 Assert(doc.MainDocumentPart!.ImageParts.Count()==1,"image part inserted");Assert(doc.MainDocumentPart.Document.Descendants<Drawing>().Count()==1,"image drawing inserted");
}
Console.WriteLine("All smoke checks passed.");
using var plain=new MemoryStream();
using(var doc=WordprocessingDocument.Create(plain,DocumentFormat.OpenXml.WordprocessingDocumentType.Document))
{
 var p=doc.AddMainDocumentPart();p.Document=new Document(new Body(new Paragraph(new Run(new Text("Sample Student Name")))));p.Document.Save();
}
Assert(Documents.Detect(plain.ToArray()).Length==0,"unmarked document opens for direct binding");
bool refused=false;try{Documents.Render(plain.ToArray(),new(),new());}catch(InvalidOperationException){refused=true;}
Assert(refused,"unbound template cannot be issued");
Console.WriteLine("V4 native Word checks passed.");
using var filtered=new MemoryStream();
using(var doc=WordprocessingDocument.Create(filtered,DocumentFormat.OpenXml.WordprocessingDocumentType.Document)){
 var part=doc.AddMainDocumentPart();part.Document=new Document(new Body(new Table(new TableRow(new TableCell(new Paragraph(Field("COURSE_NAME_AR.1.2","name"))),new TableCell(new Paragraph(Field("COURSE_SCORE","score")))))));part.Document.Save();
}
var subset=Documents.Render(filtered.ToArray(),new(),new(){
 new(){{"COURSE_STAGE","1"},{"COURSE_SEMESTER","2"},{"COURSE_NAME_AR","Physics"},{"COURSE_SCORE","89"}},
 new(){{"COURSE_STAGE","1"},{"COURSE_SEMESTER","1"},{"COURSE_NAME_AR","Math"},{"COURSE_SCORE","92"}}});
using(var doc=WordprocessingDocument.Open(new MemoryStream(subset),false))Assert(doc.MainDocumentPart!.Document.InnerText=="Physics89","semester filter applied to entire row");

// V6.3 legacy signature slots remain blank without suppressing a personal photograph.
using var legacy=new MemoryStream();
using(var doc=WordprocessingDocument.Create(legacy,DocumentFormat.OpenXml.WordprocessingDocumentType.Document)){
 var part=doc.AddMainDocumentPart();part.Document=new Document(new Body(new Paragraph(Field("LegacyCustom","Signature sample")),new Paragraph(Field("Photo","Photo sample")),new Paragraph(Field("Name","Name sample"))));part.Document.Save();
}
var oldDraft=new IssueDraft(new TemplateInfo(12,"Demo",1,"Certificate","en",3,legacy.ToArray(),"Graduates"),42,"Demo",2,"Department",new DateTime(2026,12,26),"",new(){Definition.New("LegacyCustom") with{DataType="image",SourceKey="signer.Signature",Required=true},Definition.New("Photo") with{DataType="image",SourceKey="student.Photo"},Definition.New("Name")},new(){{"LegacyCustom","old"},{"Photo",""},{"Name","Saved name"}},new(){{"LegacyCustom",png},{"Photo",png}},new(),Recipient:"Recipient",SignerIds:new int?[]{1,null,null},FillMode:"mixed");
var roundTrip=System.Text.Json.JsonSerializer.Deserialize<IssueDraft>(System.Text.Json.JsonSerializer.Serialize(oldDraft))!;
Assert(roundTrip.Template.Version==3&&roundTrip.Values["Name"]=="Saved name"&&roundTrip.Images.Count==2&&roundTrip.Recipient=="Recipient","draft snapshot round-trip");
var unsigned=IssueService.Unsigned(roundTrip);
Assert(!unsigned.Images.ContainsKey("LegacyCustom")&&unsigned.Images.ContainsKey("Photo")&&unsigned.Values["LegacyCustom"]=="","legacy signature removed while photo preserved");
var unsignedBytes=IssueService.Preview(unsigned,true);
using(var doc=WordprocessingDocument.Open(new MemoryStream(unsignedBytes),false)){
 Assert(doc.MainDocumentPart!.Document.Descendants<Drawing>().Count()==1,"only personal photo rendered");
 Assert(doc.MainDocumentPart.Document.InnerText.Contains("Saved name")&&!doc.MainDocumentPart.Document.InnerText.Contains("Signature sample"),"saved fields and blank signature");
}
Console.WriteLine("V6.3 draft and manual signature checks passed.");
var incomplete=Documents.Render(template,new(StringComparer.OrdinalIgnoreCase),new(),draftPreview:true);
using(var draftDocument=WordprocessingDocument.Open(new MemoryStream(incomplete),false)){
 var draftBody=draftDocument.MainDocumentPart!.Document.Body!;
 Assert(!draftBody.InnerText.Contains("DRAFT"),"preview preserves template without inserted draft watermark");
 Assert(draftBody.Descendants<TableRow>().Count()==1,"empty transcript has a single blank sample row");
 Assert(!draftBody.InnerText.Contains("Sample Name")&&!draftBody.InnerText.Contains("Sample course"),"no misleading sample text");
}
var incompleteRejected=false;
try{Documents.Render(template,new(StringComparer.OrdinalIgnoreCase),new());}catch(InvalidOperationException){incompleteRejected=true;}
Assert(incompleteRejected,"strict issuance still rejects empty transcript");
Assert(Documents.InspectBindings(template)["STUDENT_NAME_AR"].Native==3,"draft rendering leaves original template intact");
Assert(BackupService.BackupFilename(@"C:\SQLBackups").StartsWith(@"C:\SQLBackups\HucDoc_"),"absolute server backup path");
Assert(BackupService.BackupFilename(@"\\server\share").StartsWith(@"\\server\share\HucDoc_"),"UNC server backup path");
var relativeRejected=false;try{BackupService.BackupFilename("SQLBackups");}catch(ArgumentException){relativeRejected=true;}Assert(relativeRejected,"relative backup path blocked");
// Real Open XML validation using the same publication entry point as the WPF editor.
TemplatePublication.Validate(template,new List<Definition>(){Definition.New("STUDENT_NAME_AR")},true);
Assert(Documents.InspectBindings(template)["STUDENT_NAME_AR"].Native==3,"publication dry-run preserves original master");
var invalidPublication=false;
try{TemplatePublication.Validate(template,Array.Empty<Definition>(),true);}catch(InvalidOperationException){invalidPublication=true;}
Assert(invalidPublication,"publication refuses missing field definitions");
TemplatePublication.Validate(filtered.ToArray(),Array.Empty<Definition>(),true);
Assert(true,"course-only template can publish");
