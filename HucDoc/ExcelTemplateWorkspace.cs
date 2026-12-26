using System.Data;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
namespace HucDoc;

internal sealed class ExcelEditingSession:IDisposable
{
    readonly string dir,path;dynamic? app,book;
    public ExcelEditingSession(byte[] bytes)
    {
        ExcelTemplateEngine.CheckPackage(bytes);
        dir=Path.Combine(Path.GetTempPath(),"HucDoc_excel_"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(dir);path=Path.Combine(dir,"HucDoc_Working.xlsx");File.WriteAllBytes(path,bytes);
        try{var t=Type.GetTypeFromProgID("Excel.Application")??throw new InvalidOperationException("يتطلب الربط تثبيت Microsoft Excel.");app=Activator.CreateInstance(t)!;app.DisplayAlerts=false;app.AutomationSecurity=3;app.AskToUpdateLinks=false;book=app.Workbooks.Open(path,UpdateLinks:0,ReadOnly:false,AddToMru:false);app.Visible=true;book.Activate();}
        catch{Dispose();throw;}
    }
    public void Activate(){book!.Activate();app!.Visible=true;}
    public (string Sheet,string Address,string Picture,string Sample) Selection()
    {
        if(!string.Equals((string)app!.ActiveWorkbook.FullName,path,StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("حدد الخلايا في مصنف HucDoc_Working.xlsx.");
        dynamic selected=app.Selection;string sheet=(string)app.ActiveSheet.Name;
        try
        {
            dynamic shapes=selected.ShapeRange;
            if((int)shapes.Count!=1)throw new InvalidOperationException("حدد صورة واحدة فقط.");
            dynamic shape=shapes.Item(1);string name=(string)shape.Name;string address=((string)shape.TopLeftCell.Address).Replace("$","");
            return(sheet,address,name,name);
        }catch(Microsoft.CSharp.RuntimeBinder.RuntimeBinderException){}catch(COMException){}
        if((int)selected.Areas.Count!=1)throw new ArgumentException("حدد نطاقاً واحداً متصلاً.");
        string range=((string)selected.Address).Replace("$","");
        // Excel expands a selected merged cell to its full range. For a scalar, use its owner.
        if(selected.Cells.Count>1 && (selected.MergeCells is bool merged && merged) && (string)selected.Cells.Item(1,1).MergeArea.Address==(string)selected.Address)
            range=((string)selected.Cells.Item(1,1).Address).Replace("$","");
        else if((int)selected.Columns.Count>1 && (int)selected.Rows.Count<=200)
        {
            int cols=(int)selected.Columns.Count,rows=(int)selected.Rows.Count;bool mergedRows=true;
            for(int r=1;r<=rows;r++){dynamic a=selected.Cells.Item(r,1);dynamic m=a.MergeArea;if((int)m.Rows.Count!=1||(int)m.Columns.Count!=cols||(int)m.Column!=(int)a.Column){mergedRows=false;break;}}
            if(mergedRows)range=((string)selected.Cells.Item(1,1).Address+":"+ (string)selected.Cells.Item(rows,1).Address).Replace("$","");
        }
        string sample=Convert.ToString(selected.Cells.Item(1,1).Text)??"";
        return(sheet,range,"",sample);
    }
    public byte[] Snapshot()
    {
        string copy=Path.Combine(dir,Guid.NewGuid().ToString("N")+".xlsx");
        try{book!.SaveCopyAs(copy);return File.ReadAllBytes(copy);}finally{try{File.Delete(copy);}catch{}}
    }
    public void Dispose()
    {
        try{if(book!=null){try{book.Close(false);}finally{Marshal.FinalReleaseComObject(book);}}}catch{}
        try{if(app!=null){try{app.Quit();}finally{Marshal.FinalReleaseComObject(app);}}}catch{}
        book=null;app=null;try{Directory.Delete(dir,true);}catch{}
    }
}

public partial class MainWindow
{
    // Common searchable source picker used by Word and Excel. Stable source keys
    // remain unchanged for every existing mapping.
    StackPanel SourcePicker(IEnumerable<Choice> choices,ComboBox target)
    {
        var all=choices.ToList();var p=new StackPanel();var search=Ui.Input();
        search.ToolTip="ابحث بالعربية أو الإنجليزية أو رمز الحقل";
        var group=Choices(new[]{new Choice("all","كل المصادر"),new Choice("person","الطالب والخريج"),new Choice("signer","المسؤولون"),new Choice("order","الأوامر الجامعية"),new Choice("global","المؤسسة والقيم العامة"),new Choice("manual","إدخال يدوي والنظام")},"all");
        Ui.Label(p,"مجموعة البيانات",group);Ui.Label(p,"بحث عن الحقل",search);p.Children.Add(target);
        void Refresh(){var old=target.SelectedValue;string q=search.Text.Trim();string g=Db.Str(group.SelectedValue);
            bool Match(Choice c){var k=Db.Str(c.Value);return g switch{"person"=>k.StartsWith("student.")||k.StartsWith("graduate."),"signer"=>k.StartsWith("signer")||k.StartsWith("signature."),"order"=>k.StartsWith("order.")||k is "student.OrderNo" or "student.OrderDate","global"=>k.StartsWith("global.")||k.StartsWith("setting.")||k.StartsWith("auditor."),"manual"=>!k.Contains('.')||k.StartsWith("system."),_=>true};}
            target.ItemsSource=all.Where(c=>Equals(c.Value,old)||(Match(c)&&(c.Label.Contains(q,StringComparison.CurrentCultureIgnoreCase)||Db.Str(c.Value).Contains(q,StringComparison.OrdinalIgnoreCase)))).ToList();target.SelectedValue=old;target.IsDropDownOpen=false;}
        search.TextChanged+=(_,_)=>Refresh();group.SelectionChanged+=(_,_)=>Refresh();
        return p;
    }
    void ExcelMapFields(int templateId,int? deactivateOnPublishId,int? previousVersion,DataRow row)
    {
        user.Require("Templates.Edit");
        var original=(byte[])row["Content"];var master=row["BoundContent"] as byte[]??original;int version=(int)row["VersionNo"];
        var defs=DynamicVariables.Load(db,templateId);
        var links=ExcelTemplateEngine.Links(master);
        using var session=new ExcelEditingSession(master);
        var w=Ui.Dialog("ربط قالب Excel",510,850);w.WindowStartupLocation=WindowStartupLocation.Manual;w.Left=SystemParameters.WorkArea.Right-w.Width;w.Top=SystemParameters.WorkArea.Top;w.Topmost=true;
        var root=new DockPanel{Margin=new Thickness(14)};
        var top=new StackPanel();top.Children.Add(Ui.Text(Db.Str(row["Name"]),21,true));top.Children.Add(Ui.Text("حدد خلية أو صورة داخل Excel، ثم اربطها. للدرجات حدد نطاقاً عمودياً متصلاً. بعد الربط لا تنقل الصفوف أو الأعمدة إلا بعد تحديث الروابط.",13));
        var status=Ui.Text("",13,true);top.Children.Add(status);
        var actions=new WrapPanel();actions.Children.Add(Ui.Button("إظهار Excel",session.Activate));var pin=new CheckBox{Content="إبقاء اللوحة ظاهرة",IsChecked=true,VerticalAlignment=VerticalAlignment.Center};pin.Checked+=(_,_)=>w.Topmost=true;pin.Unchecked+=(_,_)=>w.Topmost=false;actions.Children.Add(pin);top.Children.Add(actions);
        DockPanel.SetDock(top,Dock.Top);root.Children.Add(top);
        var footer=new WrapPanel();DockPanel.SetDock(footer,Dock.Bottom);root.Children.Add(footer);
        var list=new ListBox{DisplayMemberPath="Label",BorderThickness=new Thickness(0),Background=Brushes.White};root.Children.Add(list);
        void Refresh(){list.ItemsSource=null;list.ItemsSource=links.Select(b=>new Choice(b,b.Sheet+"!"+b.Address+"  ←  "+(defs.FirstOrDefault(d=>d.Token==b.Token)?.Label??b.Token)+(b.Picture!=""?" (صورة)":""))).ToList();status.Text=links.Count+" موضع مرتبط • "+defs.Count+" حقل";}
        void PutLinks(IEnumerable<ExcelLink> next)
        {
            foreach(var b in next){var old=links.Where(x=>string.Equals(x.Sheet,b.Sheet,StringComparison.OrdinalIgnoreCase)&&(b.Picture!=""?x.Picture==b.Picture:x.Picture==""&&x.Address==b.Address)).ToList();foreach(var o in old)links.Remove(o);links.Add(b);}
            defs.RemoveAll(d=>!links.Any(b=>b.Token==d.Token));Refresh();
        }
        void Scalar()
        {
            var selected=session.Selection();if(selected.Picture==""&&ExcelTemplateEngine.ColumnRange(selected.Address).Length!=1)throw new ArgumentException("لربط حقل نصي اختر خلية واحدة. للنطاق استخدم ربط الدرجات.");
            var dialog=Ui.Dialog("مصدر الخلية",580,670);dialog.Topmost=w.Topmost;var p=new StackPanel();p.Children.Add(Ui.Text(selected.Sheet+"!"+selected.Address+" • "+selected.Sample,14,true));
            var all=Documents.AllSources(db).Where(c=>!Equals(c.Value,"gender")).ToList();
            if(selected.Picture!="")all=all.Where(c=>Equals(c.Value,"student.Photo")||Equals(c.Value,DocumentPolicy.ManualSignature)).ToList();
            else all=all.Where(c=>!Equals(c.Value,"student.Photo")).ToList();
            var existing=Choices(new[]{new Choice(null,"حقل جديد")}.Concat(defs.Where(d=>selected.Picture!=""?d.DataType=="image"||DocumentPolicy.HandSignature(d.SourceKey,d.Token):d.DataType!="image").Select(d=>new Choice(d.Token,d.Label))));
            Ui.Label(p,"إعادة استخدام حقل مرتبط",existing);
            var source=Choices(all,selected.Picture!=""?"student.Photo":"manual");p.Children.Add(SourcePicker(all,source));
            var label=Ui.Input(selected.Picture!=""?"الصورة الشخصية":"");
            var prefix=Ui.Input();var suffix=Ui.Input();var req=new CheckBox{Content="حقل إلزامي",IsChecked=selected.Picture==""};
            Ui.Label(p,"اسم الحقل",label);
            if(selected.Picture==""){Ui.Label(p,"نص ثابت قبل القيمة (اختياري)",prefix);Ui.Label(p,"نص ثابت بعد القيمة (اختياري)",suffix);}
            p.Children.Add(req);
            source.SelectionChanged+=(_,_)=>{if(source.SelectedItem is Choice c){label.Text=c.Label;req.IsChecked=!DocumentPolicy.HandSignature(Db.Str(c.Value),"")&&Db.Str(c.Value)!="student.Photo";}};
            Ui.SetDialog(dialog,p,"ربط التحديد",()=>{
                var d=defs.FirstOrDefault(x=>x.Token==Db.Str(existing.SelectedValue));
                if(d==null){string k=Db.Str(source.SelectedValue);if(k=="")throw new ArgumentException("اختر مصدر القيمة.");string token="F_"+Guid.NewGuid().ToString("N")[..16];d=Definition.New(token,defs.Count) with{Label=label.Text.Trim()==""?(source.SelectedItem as Choice)?.Label??"حقل":label.Text.Trim(),SourceKey=k,DataType=k=="student.Photo"?"image":k=="system.IssueDate"?"date":k is "student.GPA" or "student.FirstGPA" or "student.RankNo" or "student.GraduateCount"?"number":"text",Required=req.IsChecked==true,Language=k.EndsWith("En")?"en":"ar"};d=DynamicVariables.WithoutSignature(d);DynamicVariables.Validate(d);defs.Add(d);}
                PutLinks(new[]{new ExcelLink(d.Token,selected.Sheet,selected.Address,prefix.Text,suffix.Text,selected.Picture)});
            });dialog.ShowDialog();
        }
        void Grades()
        {
            var selected=session.Selection();if(selected.Picture!="")throw new ArgumentException("حدد خلايا الدرجات وليس صورة.");
            var cells=ExcelTemplateEngine.ColumnRange(selected.Address);var d=Ui.Dialog("ربط نطاق درجات",550,510);d.Topmost=w.Topmost;var p=new StackPanel();p.Children.Add(Ui.Text(selected.Sheet+"!"+selected.Address+" • "+cells.Length+" خلية",16,true));
            string[] names={"السنة الدراسية","المرحلة","الفصل","رمز المادة","اسم المادة عربي","اسم المادة English","الوحدات","الدرجة","التقدير عربي","التقدير English","الدور","الحالة","الملاحظات"};
            var field=Choices(Documents.CourseTokens.Select((k,i)=>new Choice(k,names[i])),"COURSE_SCORE");
            var stage=Ui.Input("1",true);var semester=Ui.Input("1",true);var start=Ui.Input("1",true);
            Ui.Label(p,"العمود المراد ربطه",field);Ui.Label(p,"المرحلة (كما في السجل)",stage);Ui.Label(p,"الفصل/الكورس (0 عند عدم تحديد الفصل)",semester);Ui.Label(p,"ترتيب أول مادة في هذا النطاق",start);
            Ui.SetDialog(d,p,"ربط النطاق",()=>{
                if(!int.TryParse(start.Text,out int n)||n<1)throw new ArgumentException("ترتيب غير صالح.");
                PutLinks(cells.Select((c,i)=>new ExcelLink(ExcelTemplateEngine.CourseSlot(Db.Str(field.SelectedValue),stage.Text.Trim(),semester.Text.Trim(),n+i),selected.Sheet,c)).ToArray());
            });d.ShowDialog();
        }
        void Summary()
        {
            var selected=session.Selection();if(selected.Picture!=""||ExcelTemplateEngine.ColumnRange(selected.Address).Length!=1)throw new ArgumentException("حدد خلية واحدة لملخص الدرجات.");
            var dialog=Ui.Dialog("ربط ملخص الدرجات",550,480);dialog.Topmost=w.Topmost;var p=new StackPanel();
            p.Children.Add(Ui.Text(selected.Sheet+"!"+selected.Address,16,true));
            var item=Choices(new[]{new Choice("COURSE_CREDITS.TOTAL","مجموع الوحدات"),new Choice("COURSE_SCORE.WEIGHTED","مجموع الدرجة × الوحدات"),new Choice("COURSE_SCORE.AVG","المعدل المرجح بالوحدات"),new Choice("COURSE_SCORE.COUNT","عدد المواد")},"COURSE_CREDITS.TOTAL");
            var stage=Ui.Input("1",true);var sem=Ui.Input("All",true);Ui.Label(p,"المقياس",item);Ui.Label(p,"المرحلة",stage);Ui.Label(p,"الفصل (All لجميع فصول المرحلة، أو 0 إذا كان غير محدد)",sem);
            p.Children.Add(Ui.Text("المعدل هنا مرجح بوحدات المواد؛ لا يغيّر معدل التخرج المعتمد. إذا كانت الخلية تحتوي معادلة Excel، يمكنك تركها كما هي.",12));
            Ui.SetDialog(dialog,p,"ربط الملخص",()=>{var key=Db.Str(item.SelectedValue).Split('.');var slot=ExcelTemplateEngine.CourseSlot(key[0],stage.Text.Trim(),sem.Text.Trim(),1);var token=slot[..(slot.LastIndexOf('.')+1)]+key[1];PutLinks(new[]{new ExcelLink(token,selected.Sheet,selected.Address)});});dialog.ShowDialog();
        }
        actions.Children.Add(Ui.Button("ربط خلية / صورة",Scalar,true));actions.Children.Add(Ui.Button("ربط نطاق الدرجات",Grades,true));actions.Children.Add(Ui.Button("ربط ملخص الدرجات",Summary));
        actions.Children.Add(Ui.Button("إلغاء ربط المحدد",()=>{if(list.SelectedItem is Choice c&&c.Value is ExcelLink l){links.Remove(l);defs.RemoveAll(d=>!links.Any(b=>b.Token==d.Token));Refresh();}}));
        actions.Children.Add(Ui.Button("تعديل مصدر الحقل",()=>{if(list.SelectedItem is not Choice c||c.Value is not ExcelLink l)return;var d=defs.FirstOrDefault(x=>x.Token==l.Token);if(d==null){Ui.Info("لدرجات المواد أعد تحديد النطاق وربطه.");return;}
            var dialog=Ui.Dialog("تعديل مصدر الحقل",570,580);dialog.Topmost=w.Topmost;var p=new StackPanel();
            var srcs=Documents.AllSources(db).Where(x=>l.Picture!=""?Equals(x.Value,"student.Photo")||Equals(x.Value,DocumentPolicy.ManualSignature):!Equals(x.Value,"student.Photo")&&!Equals(x.Value,"gender")).ToList();var src=Choices(srcs,d.SourceKey);p.Children.Add(SourcePicker(srcs,src));var name=Ui.Input(d.Label);Ui.Label(p,"اسم الحقل",name);var required=new CheckBox{Content="إلزامي",IsChecked=d.Required};p.Children.Add(required);
            Ui.SetDialog(dialog,p,"حفظ",()=>{string key=Db.Str(src.SelectedValue);if(key=="")throw new ArgumentException("اختر المصدر.");var updated=DynamicVariables.WithoutSignature(d with{SourceKey=key,Label=name.Text,DataType=key=="student.Photo"?"image":key=="system.IssueDate"?"date":"text",Required=required.IsChecked==true});DynamicVariables.Validate(updated);defs[defs.IndexOf(d)]=updated;Refresh();});dialog.ShowDialog();
        }));
        void Save(bool publish)
        {
            var bytes=ExcelTemplateEngine.Bind(session.Snapshot(),links);
            using var c=db.Open();using var tx=c.BeginTransaction(IsolationLevel.Serializable);var current=TemplatePublication.ReadLocked(c,tx,templateId,version);
            TemplatePublication.Validate(bytes,defs,!publish||Convert.ToBoolean(current["TypeActive"]));
            SnapshotTemplate(c,tx,templateId);
            using(var u=Db.Command(c,"UPDATE dbo.Templates SET BoundContent=@b,VersionNo=VersionNo+1,Active=CASE WHEN @pub=1 THEN 1 ELSE Active END WHERE Id=@i AND VersionNo=@v AND Removed=0",tx,("@b",bytes),("@pub",publish),("@i",templateId),("@v",version)))if(u.ExecuteNonQuery()!=1)throw new InvalidOperationException("تغير القالب؛ أعد فتحه.");
            using(var del=Db.Command(c,"DELETE dbo.TemplateVariables WHERE TemplateId=@i",tx,("@i",templateId)))del.ExecuteNonQuery();
            foreach(var d in defs)DynamicVariables.InsertMapping(c,tx,templateId,d);
            if(publish&&deactivateOnPublishId is int old&&previousVersion is int v&&old!=templateId){using var u=Db.Command(c,"UPDATE dbo.Templates SET Active=0 WHERE Id=@i AND VersionNo=@v AND Removed=0",tx,("@i",old),("@v",v));if(u.ExecuteNonQuery()!=1)throw new InvalidOperationException("تغير القالب السابق.");}
            Db.Audit(c,tx,user.Id,"Save native Excel bindings",templateId.ToString());tx.Commit();w.DialogResult=true;
        }
        footer.Children.Add(Ui.Button("حفظ وتفعيل القالب",()=>Save(true),true));footer.Children.Add(Ui.Button("حفظ فقط",()=>Save(false)));footer.Children.Add(Ui.Button("إغلاق الجلسة",w.Close));
        Refresh();w.Content=root;if(w.ShowDialog()==true)TemplatesPage();
    }
}
