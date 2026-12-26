using System.Data;
using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;
namespace HucDoc;

public static class TemplatePublication
{
    public static void Validate(byte[] content,IReadOnlyList<Definition> fields,bool typeActive)
    {
        var locations=Documents.Detect(content);
        var problem=TemplatePublicationRules.Problem(Documents.HasObsoleteMarkers(content),locations,
            locations.Where(x=>!Documents.CourseToken(x)),fields.Select(x=>x.Token),typeActive);
        if(problem!=null)throw new InvalidOperationException(problem);
        var map=fields.ToDictionary(x=>x.Token,StringComparer.OrdinalIgnoreCase);
        if(ExcelTemplateEngine.IsExcel(content))
            foreach(var link in ExcelTemplateEngine.Links(content).Where(b=>!Documents.CourseToken(b.Token)))
            {
                var field=map[link.Token];bool image=field.DataType=="image";
                if(image!=(link.Picture!="") && !(link.Picture!=""&&DocumentPolicy.HandSignature(field.SourceKey,field.Token)))
                    throw new InvalidOperationException("حدد صورة نموذجية في Excel لحقل الصورة: "+field.Label);
            }

        var chain=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var visited=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        void Visit(string key)
        {
            if(visited.Contains(key))return;
            if(!map.TryGetValue(key,out var d))throw new InvalidOperationException("حقل مرتبط غير موجود: "+key);
            if(!chain.Add(key))throw new InvalidOperationException("ارتباط دائري بين الحقول: "+d.Label);
            DynamicVariables.Validate(d);
            if(!DocumentPolicy.HandSignature(d.SourceKey,d.Token))
            {
                if(d.SourceKey=="linked"||d.DataType=="conditional")Visit(d.LinkedToken);
                if(d.DataType=="calculated")
                    foreach(Match m in Regex.Matches(d.Expression,@"\[([^\]]+)\]"))Visit(m.Groups[1].Value);
            }
            chain.Remove(key);visited.Add(key);
        }
        foreach(var field in fields)Visit(field.Token);
        // Dry-run the structure with blank data; no real students, serials or names are needed.
        // This checks repeating-table placement and supported native controls without storing the result.
        Documents.Render(content,new(StringComparer.OrdinalIgnoreCase),new(),draftPreview:true);
    }
    public static DataRow ReadLocked(SqlConnection c,SqlTransaction tx,int id,int expectedVersion)
    {
        using var cmd=Db.Command(c,@"SELECT t.Id,t.Name,t.Active,t.VersionNo,COALESCE(t.BoundContent,t.Content) EffectiveContent,t.DocumentTypeId,
 ISNULL(d.Active,1) TypeActive,t.PersonScope,t.Audience
 FROM dbo.Templates t WITH(UPDLOCK,HOLDLOCK)
 LEFT JOIN dbo.DocumentTypes d WITH(HOLDLOCK) ON d.Id=t.DocumentTypeId
 WHERE t.Id=@i AND t.Removed=0 AND t.VersionNo=@v",tx,("@i",id),("@v",expectedVersion));
        var data=new DataTable();
        using(var reader=cmd.ExecuteReader())data.Load(reader);
        if(data.Rows.Count!=1)throw new InvalidOperationException("تغير القالب لدى موظف آخر أو لم يعد متاحاً. حدّث القائمة.");
        return data.Rows[0];
    }
    public static List<Definition> ReadFields(SqlConnection c,SqlTransaction tx,int id)
    {
        using var cmd=Db.Command(c,"SELECT * FROM dbo.TemplateVariables WITH(HOLDLOCK) WHERE TemplateId=@i ORDER BY SortOrder,Id",tx,("@i",id));
        var data=new DataTable();
        using(var reader=cmd.ExecuteReader())data.Load(reader);
        return data.Rows.Cast<DataRow>().Select(r=>DynamicVariables.WithoutSignature(Definition.Read(r))).ToList();
    }
    public static void SetActive(Db db,UserSession user,int id,int expectedVersion,bool active)
    {
        user.Require("Templates.Edit");
        using var c=db.Open();
        using var tx=c.BeginTransaction(IsolationLevel.Serializable);
        var row=ReadLocked(c,tx,id,expectedVersion);
        if(active)Validate((byte[])row["EffectiveContent"],ReadFields(c,tx,id),Convert.ToBoolean(row["TypeActive"]));
        using var cmd=Db.Command(c,"UPDATE dbo.Templates SET Active=@a WHERE Id=@i AND VersionNo=@v AND Removed=0",tx,("@a",active),("@i",id),("@v",expectedVersion));
        if(cmd.ExecuteNonQuery()!=1)throw new InvalidOperationException("تغير القالب. حدّث القائمة.");
        Db.Audit(c,tx,user.Id,active?"Publish template":"Disable template",id+" • v"+expectedVersion);
        tx.Commit();
    }
}
