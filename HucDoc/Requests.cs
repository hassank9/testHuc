using System.Data;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
namespace HucDoc;

public static class RequestWorkflow
{
    public static string Label(string state)=>WorkflowPolicy.Label(state);
    public static bool CanSee(UserSession u,int owner)=>WorkflowPolicy.CanSee(owner==u.Id,u.Allows("Issue.Review"),u.Allows("Issue.Approve"));
    public static bool CanEdit(UserSession u,int owner,string state)=>WorkflowPolicy.CanEdit(u.Allows("Issue.Create"),owner==u.Id,state);
    public static bool Allows(UserSession u,int owner,string state,string next)=>WorkflowPolicy.Allows(u.Allows("Issue.Create"),u.Allows("Issue.Review"),u.Allows("Issue.Approve"),owner==u.Id,state,next);
    public static int Save(Db db,UserSession user,IssueDraft draft)=>SaveBatch(db,user,new[]{draft}).Single();
    public static List<int> SaveBatch(Db db,UserSession user,IReadOnlyList<IssueDraft> drafts)
    {
        user.Require("Issue.Create");
        if(drafts.Count>1)user.Require("Issue.Batch");
        if(drafts.Count is <1 or >100)throw new ArgumentException("الحد من 1 إلى 100 معاملة.");
        using var c=db.Open();using var tx=c.BeginTransaction();
        var ids=new List<int>();
        foreach(var draft in drafts){
            if(draft.StudentName.Length>220)throw new ArgumentException("اسم صاحب الوثيقة طويل.");
            using var cmd=Db.Command(c,"INSERT dbo.DocumentRequests(TemplateId,StudentId,PersonName,Status,Payload,CreatedBy,ChangedBy) OUTPUT INSERTED.Id VALUES(@t,@s,@n,'Draft',@p,@u,@u)",tx,("@t",draft.Template.Id),("@s",draft.StudentId),("@n",draft.StudentName),("@p",JsonSerializer.Serialize(IssueService.Unsigned(draft))),("@u",user.Id));
            int id=Convert.ToInt32(cmd.ExecuteScalar());Event(c,tx,user.Id,id,"Draft",null);ids.Add(id);
        }
        tx.Commit();return ids;
    }
    public static void Event(Microsoft.Data.SqlClient.SqlConnection c,Microsoft.Data.SqlClient.SqlTransaction tx,int uid,int id,string state,string? reason)
    {
        using var cmd=Db.Command(c,"INSERT dbo.RequestEvents(RequestId,State,ByUser,Reason) VALUES(@i,@s,@u,@r)",tx,("@i",id),("@s",state),("@u",uid),("@r",reason));cmd.ExecuteNonQuery();
        Db.Audit(c,tx,uid,"Document request "+state,id+(reason==null?"":" - "+reason));
    }
    public static void Change(Db db,UserSession user,int id,int owner,string state,byte[] rev,string next,string? reason,IssueDraft? edited=null)
    {
        if(!Allows(user,owner,state,next))throw new InvalidOperationException("لا تسمح الحالة الحالية أو الصلاحية بهذا الإجراء.");
        if(next is "Returned" or "Rejected" or "Cancelled" && string.IsNullOrWhiteSpace(reason))throw new ArgumentException("السبب مطلوب.");
        if(reason?.Length>500)throw new ArgumentException("السبب طويل.");
        if(edited!=null && (string.IsNullOrWhiteSpace(edited.StudentName)||edited.StudentName.Length>220))throw new ArgumentException("اسم صاحب الوثيقة غير صالح.");
        if(edited!=null && !CanEdit(user,owner,state))throw new InvalidOperationException("لا يمكن تعديل هذه المعاملة.");
        using var c=db.Open();using var tx=c.BeginTransaction();
        using var cmd=Db.Command(c,@"UPDATE dbo.DocumentRequests SET Status=@n,ChangedBy=@u,UpdatedAt=SYSUTCDATETIME(),Reason=@why,Payload=COALESCE(@p,Payload),PersonName=COALESCE(@name,PersonName)
 WHERE Id=@i AND Status=@old AND Revision=@r AND CreatedBy=@owner",tx,("@n",next),("@u",user.Id),("@why",reason),("@p",edited==null?null:JsonSerializer.Serialize(IssueService.Unsigned(edited))),("@name",edited?.StudentName),("@i",id),("@old",state),("@r",rev),("@owner",owner));
        if(cmd.ExecuteNonQuery()!=1)throw new InvalidOperationException("تغيرت المعاملة لدى موظف آخر. أعد التحديث.");
        Event(c,tx,user.Id,id,next,reason);tx.Commit();
    }
}

