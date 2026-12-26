using System.Data;
using System.Windows.Controls;
namespace HucDoc;
public partial class MainWindow
{
    void ArchiveExtras(WrapPanel bar, DataGrid grid, Action reload)
    {
        int Id() => Db.Id(Ui.Selected(grid));
        void AttachSigned(bool scan)
        {
                user.Require("Files.Edit");
                var id = Id();
                var f = Files5.Pick(false,scan);
                if (!f.HasValue)
                    return;
                using var c = db.Open();
                using var tx = c.BeginTransaction();
                using var cmd = Db.Command(c, "INSERT dbo.ArchiveFiles(DocumentId,Content,Ext,ByUser) VALUES(@i,@b,@e,@u)", tx, ("@i", id), ("@b", f.Value.Bytes), ("@e", System.IO.Path.GetExtension(f.Value.Name)), ("@u", user.Id));
                cmd.ExecuteNonQuery();
                Db.Audit(c, tx, user.Id, "Attach signed copy", id.ToString());
                tx.Commit();
                Ui.Info("تم حفظ النسخة الموقعة بجانب الأصل دون استبداله.");
        }
        if(user.Allows("Files.Edit")) {bar.Children.Add(Ui.Button("إرفاق نسخة موقعة",()=>AttachSigned(false)));bar.Children.Add(Ui.Button("مسح النسخة الموقعة",()=>AttachSigned(true)));}
        if (user.Allows("Files.View"))
            bar.Children.Add(Ui.Button("النسخ الموقعة", () =>
            {
                var t = db.Query("SELECT f.Id,f.AddedAt,f.Ext,u.DisplayName FROM dbo.ArchiveFiles f JOIN dbo.AppUsers u ON f.ByUser=u.Id WHERE DocumentId=@i ORDER BY f.Id DESC", ("@i", Id()));
                var w = Ui.Dialog("النسخ الموقعة", 620, 480);
                var g = Ui.Grid(t, ("AddedAt", "التاريخ"), ("Ext", "النوع"), ("DisplayName", "الموظف"));
                var a = new WrapPanel();
                a.Children.Add(Ui.Button("معاينة", () => { var r = Ui.Selected(g); Files5.Open((byte[])db.Scalar("SELECT Content FROM dbo.ArchiveFiles WHERE Id=@i", ("@i", Db.Id(r)))!, "file" + r["Ext"]); }));
                w.Content = TableLayout(g, t, a);
                w.ShowDialog();
            }));
        if (user.Allows("Archive.Print"))
            bar.Children.Add(Ui.Button("تحديث حالة المعاملة", () =>
            {
                var r = Ui.Selected(grid);
                string old = Db.Str(r["ProcessState"]);
                var w = Ui.Dialog("متابعة المعاملة", 480, 290);
                var p = new StackPanel();
                var states=new[]{"معتمدة","مطبوعة","موقعة ومختومة","مسلّمة"};
                var index=Array.IndexOf(states,old);
                if(index<0||index==states.Length-1)throw new InvalidOperationException("لا توجد مرحلة تالية لهذه المعاملة.");
                var choice=Choices(new[]{new Choice(states[index+1],states[index+1])});
                p.Children.Add(Ui.Text("الحالة الحالية: "+old,14,true));
                Ui.Label(p, "الحالة", choice);
                Ui.SetDialog(w, p, "تحديث", () =>
                {
                    using var c = db.Open();
                    using var tx = c.BeginTransaction();
                    using var cmd = Db.Command(c, "UPDATE dbo.IssuedDocuments SET ProcessState=@n WHERE Id=@i AND ProcessState=@old AND Status='Issued'", tx, ("@i", Db.Id(r)), ("@n", choice.SelectedValue), ("@old", old));
                    if (cmd.ExecuteNonQuery() != 1)
                        throw new ArgumentException("السجل ملغى أو تغير.");
                    Db.Audit(c, tx, user.Id, "Document state", r["DocumentNo"] + " " + old + " → " + choice.SelectedValue);
                    tx.Commit();
                });
                if (w.ShowDialog() == true)
                    reload();
            }));
    }
}
