using System.Data;
using HucDoc;
using Microsoft.Data.SqlClient;
using Microsoft.SqlServer.TransactSql.ScriptDom;
int count=0;
void Check(bool result,string name)
{
    if(!result) throw new Exception("FAIL "+name);
    Console.WriteLine("PASS "+name);count++;
}
using var cn=new SqlConnection();
using var cmd=Db.Command(cn,"SELECT @id,@rev,@sr,@OrderId,@Photo",null,
    ("@id",Db.Typed(SqlDbType.Int,null)),
    ("@rev",Db.Typed(SqlDbType.Binary,null,8)),
    ("@sr",Db.Typed(SqlDbType.Binary,null,8)),
    ("@OrderId",Db.Typed(SqlDbType.Int,null)),
    ("@Photo",Db.Typed(SqlDbType.VarBinary,null,-1)));
Check(cmd.Parameters["@id"].SqlDbType==SqlDbType.Int && cmd.Parameters["@id"].Value==DBNull.Value,"new graduate ID typed NULL");
foreach(var key in new[]{"@rev","@sr"})
    Check(cmd.Parameters[key].SqlDbType==SqlDbType.Binary && cmd.Parameters[key].Size==8 && cmd.Parameters[key].Value==DBNull.Value,key+" NULL typed binary(8), never nvarchar");
Check(cmd.Parameters["@OrderId"].SqlDbType==SqlDbType.Int && cmd.Parameters["@OrderId"].Value==DBNull.Value,"optional university order typed NULL");
Check(cmd.Parameters["@Photo"].SqlDbType==SqlDbType.VarBinary && cmd.Parameters["@Photo"].Size==-1,"optional photo typed varbinary(max)");
using var update=Db.Command(cn,"SELECT @rev",null,("@rev",Db.Typed(SqlDbType.Binary,new byte[8],8)));
Check(update.Parameters["@rev"].Value is byte[] b && b.Length==8,"existing rowversion remains binary");
var info=new SqlConnectionStringBuilder(new ConnectionSettings("192.168.1.10","HucDoc",false,"employee",false).Build("test-password"));
Check(info.DataSource=="tcp:192.168.1.10,1433","bare IPv4 resolves to TCP default port");
Check(info.InitialCatalog=="HucDoc" && !info.IntegratedSecurity && info.UserID=="employee","SQL authentication and database");
Check(!info.TrustServerCertificate && info.Encrypt==SqlConnectionEncryptOption.Mandatory,"secure TLS defaults");
Check(new Db(info.ConnectionString).ConnectionInfo.Password=="","connection status must not expose SQL password");
var remote=new SqlConnectionStringBuilder(new ConnectionSettings("192.168.1.10,1444","HucDoc",true,"",false).Build(""));
Check(remote.DataSource=="192.168.1.10,1444" && remote.IntegratedSecurity,"custom port and Windows authentication");
foreach(var name in new[]{"10_Upgrade_v6_1.sql","11_Verify_v6_1.sql","12_Upgrade_v6_3.sql","13_Verify_v6_3.sql","12_Upgrade_v6_3_Demo.sql","13_Verify_v6_3_Demo.sql"})
{
    var parser=new TSql160Parser(true);
    using var reader=File.OpenText(Path.Combine(AppContext.BaseDirectory,name));
    parser.Parse(reader,out var errors);
    Check(errors.Count==0,name+" syntax "+string.Join(" / ",errors.Select(e=>$"{e.Line}:{e.Message}")));
}
// Parse actual parameterized T-SQL command from the application source.
var graduate=File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"GraduateEdit.source"));
var start=graduate.IndexOf("Db.Command(c,@\"")+ "Db.Command(c,@\"".Length;
var end=graduate.IndexOf("\",tx,args.ToArray()",start);
var sql=graduate[start..end];
new TSql160Parser(true).Parse(new StringReader(sql),out var graduateErrors);
Check(graduateErrors.Count==0,"graduate insert/update SQL syntax "+string.Join(" / ",graduateErrors.Select(e=>e.Message)));
Check(sql.Contains("IF @OrderId IS NOT NULL AND NOT EXISTS(SELECT 1 FROM dbo.OrderStudents"),"no order relationship insert when absent");
var signer=new SignerRecord(5,"أ. سامر","Samer","العميد","Dean","أستاذ","Professor",null);
Check(signer.Value("NameAndTitleAr")=="أ. سامر\nالعميد","Arabic signer name and position preserve exact values");
Check(signer.Value("NameAndTitleEn")=="Samer\nDean","English signer name and position");
Check(SignerRecord.Combine("Samer","")=="Samer","missing title adds no extra line");
Check(SignerDirectory.Slot("signer3.NameAr")==2 && SignerDirectory.Slot("student.NameAr")==-1,"signer slot detection");
var values=new Dictionary<string,string>();
SignerDirectory.Apply(values,0,signer);
SignerDirectory.Apply(values,1,signer with {NameAr="مدقق",TitleAr="رئيس القسم"});
Check(values["signer.NameAr"]=="أ. سامر" && values["signer2.NameAndTitleAr"]=="مدقق\nرئيس القسم","independent signer slots");
SignerDirectory.Apply(values,0,null);
Check(values["signer.NameAndTitleAr"]=="" && values["signer.TitleAr"]=="" && values["signer2.NameAr"]=="مدقق","clear one slot without affecting others");
Check(DocumentPolicy.AllowsPerson("Students",false)&&!DocumentPolicy.AllowsPerson("Students",true),"student templates exclude graduates");
Check(DocumentPolicy.AllowsPerson("Graduates",true)&&!DocumentPolicy.AllowsPerson("Graduates",false),"graduate templates exclude students");
Check(DocumentPolicy.AllowsPerson("All",true)&&DocumentPolicy.AllowsPerson("All",false)&&!DocumentPolicy.AllowsPerson("invalid",true),"shared scope and invalid scope");
Check(DocumentPolicy.HandSignature("signer.Signature","Custom")&&DocumentPolicy.HandSignature("signer3.Signature","Custom")&&DocumentPolicy.HandSignature("manual","SIGNATURE_2"),"legacy electronic signature mappings are blocked");
Check(DocumentPolicy.HandSignature("signature.manual","Blank")&&!DocumentPolicy.HandSignature("signer.NameAndTitleAr","Responsible")&&!DocumentPolicy.HandSignature("student.Photo","Photo"),"manual signature slot does not remove names or personal photos");
Check(GradeInput.Parse("٩٨٫٥٠")==98.5m&&GradeInput.Parse("۸۵,۲۵")==85.25m,"Arabic and Persian grades");
Check(GradeInput.Parse("")==null&&GradeInput.Parse("0")==0&&GradeInput.Parse("100")==100,"empty score distinct from zero; range boundaries");
foreach(var invalid in new[]{"101","-1","2.345","xyz","100.01"})
{
    bool thrown=false;try{GradeInput.Parse(invalid);}catch(ArgumentException){thrown=true;}
    Check(thrown,"reject invalid grade "+invalid);
}
var demo=Path.Combine(AppContext.BaseDirectory,"Demo");
foreach(var f in Directory.GetFiles(demo,"*.sql"))
{
    var input=string.Join("\n",File.ReadAllLines(f).Where(l=>!l.TrimStart().StartsWith(":ON ERROR")));
    new TSql160Parser(true).Parse(new StringReader(input),out var errors);
    Check(errors.Count==0,Path.GetFileName(f)+" SQL syntax "+string.Join(" / ",errors.Select(e=>$"{e.Line}:{e.Message}")));
}
using(var countJson=System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(demo,"EXPECTED_COUNTS.json"))))
    Check(countJson.RootElement.GetProperty("students").GetInt32()+countJson.RootElement.GetProperty("graduates").GetInt32()==1000,"1000 unique planned people");
var templates=Directory.GetFiles(Path.Combine(demo,"Templates"),"*.docx");
Check(templates.Length==8,"8 native demo templates");
foreach(var f in templates)
{
    using var doc=DocumentFormat.OpenXml.Packaging.WordprocessingDocument.Open(f,false);
    var errors=new DocumentFormat.OpenXml.Validation.OpenXmlValidator().Validate(doc).ToList();
    Check(errors.Count==0,Path.GetFileName(f)+" Open XML structure "+string.Join(" | ",errors.Take(5).Select(e=>e.Description)));
    var tags=doc.MainDocumentPart!.Document.Descendants<DocumentFormat.OpenXml.Wordprocessing.Tag>().Select(t=>t.Val?.Value).ToArray();
    Check(tags.Contains("HucDoc:Responsible"),Path.GetFileName(f)+" native responsible control");
    var signature=doc.MainDocumentPart.Document.Descendants<DocumentFormat.OpenXml.Wordprocessing.SdtElement>().SingleOrDefault(e=>e.SdtProperties?.GetFirstChild<DocumentFormat.OpenXml.Wordprocessing.Tag>()?.Val?.Value=="HucDoc:Signature");
    Check(signature!=null && string.IsNullOrWhiteSpace(signature.InnerText),Path.GetFileName(f)+" manual signature slot is blank");
}
Console.WriteLine($"{count} regression checks passed.");

Check(BackupService.BackupFilename(@"C:\SQLBackups").StartsWith(@"C:\SQLBackups\HucDoc_"),"server drive backup path");
Check(BackupService.BackupFilename(@"\\server\share").StartsWith(@"\\server\share\HucDoc_"),"server UNC backup path");
bool badPath=false;try{BackupService.BackupFilename("SQLBackups");}catch(ArgumentException){badPath=true;}Check(badPath,"relative backup path rejected");
var requestSource=File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"RequestWorkspace.source"));
var rsStart=requestSource.IndexOf("const string RequestSelect=@\"")+ "const string RequestSelect=@\"".Length;
var rsEnd=requestSource.IndexOf("\";",rsStart);
var select=requestSource[rsStart..rsEnd]+" AND (@id IS NULL OR r.Id=@id) ORDER BY r.UpdatedAt DESC,r.Id DESC";
new TSql160Parser(true).Parse(new StringReader(select),out var requestErrors);
Check(requestErrors.Count==0,"document request queue query syntax");
Console.WriteLine($"{count} total regression checks passed.");

string? Readiness(bool obsolete,string[] locations,string[] nonCourse,string[] defs,bool typeActive=true)=>TemplatePublicationRules.Problem(obsolete,locations,nonCourse,defs,typeActive);
Check(Readiness(false,new[]{"PERSON"},new[]{"PERSON"},new[]{"person"})==null,"custom one-field template ready; case-insensitive bindings");
Check(Readiness(false,new[]{"A","B","C"},new[]{"A","B","C"},new[]{"A","B","C"})==null,"three-field imported template ready");
Check(Readiness(false,new[]{"COURSE_NAME_AR"},Array.Empty<string>(),Array.Empty<string>())==null,"course-only template not blocked by zero mapping count");
Check(Readiness(false,Array.Empty<string>(),Array.Empty<string>(),Array.Empty<string>())!=null,"unbound template stays disabled");
Check(Readiness(true,new[]{"A"},new[]{"A"},new[]{"A"})!=null,"obsolete markers block publication");
Check(Readiness(false,new[]{"A"},new[]{"A"},Array.Empty<string>())!=null,"unmapped native location blocks publication");
Check(Readiness(false,new[]{"A"},new[]{"A"},new[]{"A","B"})!=null,"unused mapping blocks publication");
Check(Readiness(false,new[]{"A"},new[]{"A"},new[]{"A","a"})!=null,"duplicate mapping blocks publication");
Check(Readiness(false,new[]{"A"},new[]{"A"},new[]{"A"},false)!=null,"inactive document type blocks publication");
var nativeSource=File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"NativeWordWorkspace.source"));
var templateSource=File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"TemplatePages.source"));
var publicationSource=File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"TemplatePublication.source"));
Check(nativeSource.Contains("Active=CASE WHEN @publish=1 THEN 1 ELSE Active END")&&nativeSource.Contains("Save(true)")&&nativeSource.Contains("Save(false)"),"binding save explicitly activates or preserves state");
Check(templateSource.Contains("تفعيل واستخدام")&&templateSource.Contains("TemplatePublication.SetActive(db,user,id,version,true)"),"existing inactive template visible activation pathway");
Check(publicationSource.Contains("IsolationLevel.Serializable")&&publicationSource.Contains("VersionNo=@v AND Removed=0"),"publication locks and optimistic version check");
Check(publicationSource.Contains("UPDATE dbo.Templates SET Active=@a WHERE")&&!publicationSource.Contains("BoundContent=@"),"activation alone does not modify file content or mappings");
Console.WriteLine($"{count} total regression checks passed including publication.");
