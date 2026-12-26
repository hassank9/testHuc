using System.Data;
using System.Text.Json;
using System.Windows.Controls;
using Microsoft.Data.SqlClient;
namespace HucDoc;
public partial class MainWindow
{
    void SnapshotTemplate(SqlConnection c, SqlTransaction tx, int id)
    {
        using var lockRow = Db.Command(c, "SELECT Id FROM dbo.Templates WITH(UPDLOCK,HOLDLOCK) WHERE Id=@i AND Removed=0", tx, ("@i", id));
        if (lockRow.ExecuteScalar() == null)
            throw new InvalidOperationException("القالب غير متاح.");
        using var read = Db.Command(c, "SELECT * FROM dbo.TemplateVariables WHERE TemplateId=@i ORDER BY SortOrder,Id", tx, ("@i", id));
        var t = new DataTable();
        using (var rdr = read.ExecuteReader())
            t.Load(rdr);
        var json = JsonSerializer.Serialize(t.AsEnumerable().Select(Definition.Read).ToList());
        using var save = Db.Command(c, "INSERT dbo.TemplateHistory(TemplateId,VersionNo,Content,Mappings,ByUser) SELECT Id,VersionNo,COALESCE(BoundContent,Content),@m,@u FROM dbo.Templates WHERE Id=@i", tx, ("@i", id), ("@m", json), ("@u", user.Id));
        save.ExecuteNonQuery();
    }
    void BindingHistory(int id)
    {
        user.RequireAdmin();
        var t = db.Query("SELECT h.Id,h.VersionNo,h.SavedAt,u.DisplayName FROM dbo.TemplateHistory h JOIN dbo.AppUsers u ON u.Id=h.ByUser WHERE h.TemplateId=@i ORDER BY h.Id DESC", ("@i", id));
        var g = Ui.Grid(t, ("VersionNo", "الإصدار"), ("SavedAt", "تاريخ الحفظ"), ("DisplayName", "حفظ النسخة السابقة"));
        var w = Ui.Dialog("تاريخ ملف Word وتعريفات الحقول", 700, 530);
        var a = new WrapPanel();
        a.Children.Add(Ui.Button("معاينة", () => OpenWordCopy((byte[])db.Scalar("SELECT Content FROM dbo.TemplateHistory WHERE Id=@i", ("@i", Db.Id(Ui.Selected(g))))!, "history")));
        a.Children.Add(Ui.Button("استعادة الملف والحقول", () =>
        {
            int h = Db.Id(Ui.Selected(g));
            if (!Ui.Confirm("استعادة الربط السابق كإصدار جديد؟ لا تتغير الوثائق الصادرة."))
                return;
            using var c = db.Open();
            using var tx = c.BeginTransaction(IsolationLevel.Serializable);
            SnapshotTemplate(c, tx, id);
            using var read = Db.Command(c, "SELECT Mappings FROM dbo.TemplateHistory WHERE Id=@h AND TemplateId=@i", tx, ("@i", id), ("@h", h));
            var defs = JsonSerializer.Deserialize<List<Definition>>((string)read.ExecuteScalar()!)!;
            using var cmd = Db.Command(c, "UPDATE dbo.Templates SET BoundContent=(SELECT Content FROM dbo.TemplateHistory WHERE Id=@h),VersionNo=VersionNo+1 WHERE Id=@i; DELETE dbo.TemplateVariables WHERE TemplateId=@i", tx, ("@i", id), ("@h", h));
            cmd.ExecuteNonQuery();
            foreach (var d in defs)
                DynamicVariables.InsertMapping(c, tx, id, d with
                {
                    VariableId = null
                });
            Db.Audit(c, tx, user.Id, "Restore Word mapping", h.ToString());
            tx.Commit();
            w.DialogResult = true;
        }, true));
        w.Content = TableLayout(g, t, a);
        if (w.ShowDialog() == true)
            TemplatesPage();
    }
    void CloneTemplate(int id)
    {
        user.RequireAdmin();
        var name = Ui.Prompt("استنساخ", "اسم النسخة الجديدة").Trim();
        if (name == "")
            return;
        using var c = db.Open();
        using var tx = c.BeginTransaction(IsolationLevel.Serializable);
        using var cmd = Db.Command(c, @"INSERT dbo.Templates(Name,Language,OriginalName,Content,BoundContent,Active,DocumentTypeId,Audience,PersonScope) OUTPUT INSERTED.Id SELECT @n,Language,OriginalName,Content,BoundContent,0,DocumentTypeId,Audience,PersonScope FROM dbo.Templates WHERE Id=@i AND Removed=0", tx, ("@n", name), ("@i", id));
        int next = (int)cmd.ExecuteScalar()!;
        using var copy = Db.Command(c, @"INSERT dbo.TemplateVariables(TemplateId,VariableId,Token,Label,DataType,Language,SourceKey,DefaultText,ReferenceTableId,GenderRuleId,LinkedToken,Expression,Options,MaleText,FemaleText,Required,SortOrder)
   SELECT @n,VariableId,Token,Label,DataType,Language,SourceKey,DefaultText,ReferenceTableId,GenderRuleId,LinkedToken,Expression,Options,MaleText,FemaleText,Required,SortOrder FROM dbo.TemplateVariables WHERE TemplateId=@i;
   INSERT dbo.TemplateSignatories(TemplateId,Slot,SignatoryId,PositionId) SELECT @n,Slot,SignatoryId,PositionId FROM dbo.TemplateSignatories WHERE TemplateId=@i", tx, ("@n", next), ("@i", id));
        copy.ExecuteNonQuery();
        Db.Audit(c, tx, user.Id, "Clone template", next.ToString());
        tx.Commit();
        TemplatesPage();
    }
}
