using System.Data;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.IO;
namespace HucDoc;
public partial class MainWindow
{
    void StudentProfile(int id,Action reload)
    {
        user.Require("Students.View");
        var r=db.Query(Catalogs.Students.Query.Replace("WHERE NOT EXISTS(SELECT 1 FROM dbo.Graduates g WHERE g.StudentId=s.Id) ORDER BY s.NameAr","WHERE s.Id=@id"),("@id",id)).AsEnumerable().SingleOrDefault()??throw new InvalidOperationException("تعذر العثور على السجل.");
        var g=db.Query(@"SELECT g.*,d.NameAr Department,st.NameAr Study,er.NameAr ExamRound,o.OrderNo,o.OrderDate FROM dbo.Graduates g JOIN dbo.Departments d ON d.Id=g.DepartmentId JOIN dbo.ReferenceValues st ON st.Id=g.StudyTypeId JOIN dbo.ReferenceValues er ON er.Id=g.ExamRoundId LEFT JOIN dbo.UniversityOrders o ON o.Id=g.OrderId WHERE g.StudentId=@id",("@id",id)).AsEnumerable().SingleOrDefault();
        var w=Ui.Dialog(g==null?"الملف الأكاديمي للطالب":"الملف الأكاديمي للخريج",1160,820);
        var root=new DockPanel{Margin=new Thickness(18)};
        string Val(DataRow row,string key)=>row.Table.Columns.Contains(key)?Db.Str(row[key]):"";
        var header=new DockPanel();var identity=new StackPanel();identity.Children.Add(Ui.Text(Val(g??r,"NameAr"),25,true));identity.Children.Add(Ui.Text(Val(g??r,"NameEn"),15));
        identity.Children.Add(Ui.Text(string.Join("  •  ",new[]{g==null?"طالب":"خريج",Val(g??r,"Department"),g==null?Val(r,"StudyType"):Val(g,"Study"),g==null?Val(r,"Stage"):Val(g,"GraduationYear")}.Where(x=>x!="")),14));
        if(g!=null&&g["Photo"] is byte[] photo&&photo.Length>0){try{var img=new System.Windows.Media.Imaging.BitmapImage();using var stream=new MemoryStream(photo);img.BeginInit();img.CacheOption=System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;img.StreamSource=stream;img.EndInit();img.Freeze();var picture=new Image{Source=img,Width=85,Height=95,Stretch=Stretch.Uniform,Margin=new Thickness(10)};DockPanel.SetDock(picture,Dock.Left);header.Children.Add(picture);}catch{}}
        header.Children.Add(identity);var top=Ui.Card(header);top.Background=(Brush)Application.Current.FindResource("SoftAccent");DockPanel.SetDock(top,Dock.Top);root.Children.Add(top);
        var actions=new WrapPanel();
        void Reopen(){w.Close();reload();Dispatcher.BeginInvoke(new Action(()=>Ui.Run(()=>StudentProfile(id,reload))));}
        if(g==null&&user.Allows("Students.Edit"))actions.Children.Add(Ui.Button("تعديل البيانات",()=>{var map=Forms.Edit(db,Catalogs.Students,Db.ToMap(r));if(map==null)return;map["OriginalRowVersion"]=r["RowVersion"];Forms.Save(db,user,Catalogs.Students,map,id);Reopen();},true));
        if(g!=null&&user.Allows("Graduates.Approve"))actions.Children.Add(Ui.Button("تعديل بيانات الخريج",()=>{w.Close();EditGraduate(id);},true));
        actions.Children.Add(Ui.Button("إدخال الدرجات",()=>{GradeWorkspace(id);Reopen();}));
        if(user.Allows("Files.View"))actions.Children.Add(Ui.Button("إدارة المرفقات",()=>{StudentFiles(id);Reopen();}));
        if(user.Allows("Issue.Create"))actions.Children.Add(Ui.Button("إصدار وثيقة",()=>{w.Close();IssuePage(id);},true));
        actions.Children.Add(Ui.Button("إغلاق",()=>w.Close()));var bottom=Ui.Card(actions);DockPanel.SetDock(bottom,Dock.Bottom);root.Children.Add(bottom);
        var tabs=new TabControl();root.Children.Add(tabs);
        void Tab(string title,UIElement body,bool scroll=true)=>tabs.Items.Add(new TabItem{Header=title,Content=scroll?new ScrollViewer{Content=body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto}:body});
        Border Info(DataRow row,params (string Key,string Label)[] fields){var grid=new System.Windows.Controls.Primitives.UniformGrid{Columns=3};foreach(var (key,label) in fields){var p=new StackPanel{Margin=new Thickness(10)};var l=Ui.Text(label,12,true);l.Foreground=Brushes.DimGray;p.Children.Add(l);var value=Val(row,key);p.Children.Add(Ui.Text(value==""?"—":value,16));grid.Children.Add(p);}return Ui.Card(grid);}
        var courses=db.Query("SELECT Stage,Semester,NameAr,NameEn,Credits,Score,AcademicYear FROM dbo.Courses WHERE StudentId=@i ORDER BY Stage,Semester,SortOrder,Id",("@i",id));
        int missingScores=courses.AsEnumerable().Count(c=>c.IsNull("Score"));
        var overview=new StackPanel();var stats=new System.Windows.Controls.Primitives.UniformGrid{Columns=3};
        void Metric(string label,string value,Brush tone){var p=new StackPanel();p.Children.Add(Ui.Text(label,13,true));var n=Ui.Text(value,27,true);n.Foreground=tone;p.Children.Add(n);var c=Ui.Card(p);c.Margin=new Thickness(4);stats.Children.Add(c);}
        Metric("المواد المسجلة",courses.Rows.Count.ToString(),Brushes.SteelBlue);Metric("درجات غير مدخلة",missingScores.ToString(),missingScores>0?Brushes.DarkOrange:Brushes.SeaGreen);
        string[] missing=Array.Empty<string>();int required=0;
        if(user.Allows("Files.View")){missing=Missing(id);required=Convert.ToInt32(db.Scalar("SELECT COUNT(DISTINCT r.Category) FROM dbo.FileRules r JOIN dbo.Students s ON s.Id=@i WHERE (r.DepartmentId IS NULL OR r.DepartmentId=s.DepartmentId) AND (r.ChannelId IS NULL OR r.ChannelId=s.AdmissionChannelId) AND (r.StudentId IS NULL OR r.StudentId=s.Id)",("@i",id)));Metric("المرفقات الناقصة",required==0?"غير محدد":missing.Length.ToString(),missing.Length>0?Brushes.DarkOrange:Brushes.SteelBlue);}
        overview.Children.Add(stats);var checks=new StackPanel();checks.Children.Add(Ui.Text("مراجعة اكتمال الملف",18,true));
        var blanks=new List<string>();foreach(var (key,label) in new[]{("NameEn","الاسم الإنجليزي"),("Department","القسم"),("AdmissionYear","سنة القبول")})if(Val(g??r,key)=="")blanks.Add(label);
        if(blanks.Count>0)checks.Children.Add(Ui.Text("بيانات تحتاج استكمالاً: "+string.Join("، ",blanks),14,true));
        if(courses.Rows.Count==0)checks.Children.Add(Ui.Text("لم تُسجل مواد دراسية بعد.",14));
        if(user.Allows("Files.View")){checks.Children.Add(Ui.Text(required==0?"لم تُعرّف قواعد مرفقات لهذا الملف.":missing.Length==0?"المرفقات المطلوبة مكتملة حسب القواعد المسجلة.":"مرفقات مطلوبة ناقصة: "+string.Join("، ",missing),14,true));}
        if(g!=null&&g.IsNull("OrderId"))checks.Children.Add(Ui.Text("الأمر الجامعي غير محدد (اختياري؛ يمكن تعبئته عند الإصدار).",13));
        if(blanks.Count==0&&missingScores==0&&courses.Rows.Count>0)checks.Children.Add(Ui.Text("الحقول الأساسية والدرجات المسجلة مكتملة.",13));
        overview.Children.Add(Ui.Card(checks));
        if(g!=null)overview.Children.Add(Info(g,("GPA","معدل التخرج"),("RankNo","التسلسل"),("FirstGPA","معدل الأول"),("GraduateCount","عدد الدفعة"),("GraduationYear","سنة التخرج"),("ExamRound","الدور"),("OrderNo","الأمر الجامعي"),("OrderDate","تاريخ الأمر"),("ApprovedAt","تاريخ الاعتماد")));
        else overview.Children.Add(Info(r,("StudentNo","الرقم الجامعي"),("Department","القسم"),("Stage","المرحلة"),("StudyType","الدراسة"),("AdmissionYear","القبول"),("StudentState","الحالة")));
        Tab("نظرة عامة",overview);
        var personal=new StackPanel();personal.Children.Add(Info(r,("NameAr","الاسم العربي"),("NameEn","الاسم الإنجليزي"),("StudentNo","الرقم"),("Gender","الجنس"),("Province","المحافظة"),("SchoolAverage","معدل الإعدادية"),("SchoolGraduationYear","تخرج الإعدادية"),("SchoolCertificate","وثيقة الإعدادية"),("CertificateVerification","صحة الصدور"),("MedicalExam","الفحص الطبي"),("Notes","ملاحظات"),("Notes2","ملاحظات إضافية")));if(g!=null)personal.Children.Add(Info(g,("BirthAr","التولد عربي"),("BirthEn","التولد English")));Tab("البيانات الشخصية",personal);
        var academic=new StackPanel();academic.Children.Add(Info(r,("Stage1","المرحلة الأولى"),("Stage2","الثانية"),("Stage3","الثالثة"),("Stage4","الرابعة"),("Stage5","الخامسة"),("FailedYears","سنوات الرسوب"),("Training","التدريب الأول"),("Training2","التدريب الثاني")));var groupGrid=new System.Windows.Controls.Primitives.UniformGrid{Columns=2};
        foreach(var group in courses.AsEnumerable().GroupBy(c=>(Stage:Db.Str(c["Stage"]),Term:Db.Str(c["Semester"])))){var items=group.CopyToDataTable();var p=new StackPanel();p.Children.Add(Ui.Text("المرحلة "+group.Key.Stage+"  •  الفصل "+group.Key.Term,15,true));var grid=Ui.Grid(items,("NameAr","المادة"),("Credits","الوحدات"),("Score","الدرجة"));grid.Height=Math.Min(320,47+44*items.Rows.Count);p.Children.Add(grid);var card=Ui.Card(p);card.Margin=new Thickness(4);groupGrid.Children.Add(card);}academic.Children.Add(groupGrid);Tab("المراحل والدرجات",academic);
        if(user.Allows("Files.View")){var files=db.Query("SELECT Id,Category,FileName,AddedAt,CurrentFile FROM dbo.StudentFiles WHERE StudentId=@i ORDER BY CurrentFile DESC,Id DESC",("@i",id));var grid=Ui.Grid(files,("Category","النوع"),("FileName","اسم الملف"),("AddedAt","التاريخ"),("CurrentFile","ساري"));grid.MouseDoubleClick+=(_,_)=>Ui.Run(()=>{var row=Ui.Selected(grid);Files5.Open((byte[])db.Scalar("SELECT Content FROM dbo.StudentFiles WHERE Id=@f AND StudentId=@i",("@f",Db.Id(row)),("@i",id))!,Db.Str(row["FileName"]));});var panel=new DockPanel();var notice=Ui.Text(required==0?"لا توجد قواعد مرفقات لهذا الملف.":missing.Length==0?"المرفقات المطلوبة مكتملة.":"النواقص: "+string.Join("، ",missing),16,true);DockPanel.SetDock(notice,Dock.Top);panel.Children.Add(notice);panel.Children.Add(grid);Tab("المرفقات والنواقص",panel,false);}
        var events=db.Query("SELECT e.HappenedAt,v.NameAr,o.OrderNo,o.OrderDate,o.Subject FROM dbo.StudentEvents e LEFT JOIN dbo.ReferenceValues v ON v.Id=e.StateId LEFT JOIN dbo.UniversityOrders o ON o.Id=e.OrderId WHERE e.StudentId=@i ORDER BY e.Id DESC",("@i",id));Tab("الحركات والأوامر",Ui.Grid(events,("HappenedAt","التاريخ"),("NameAr","الحالة"),("OrderNo","الأمر"),("OrderDate","تاريخه"),("Subject","الموضوع")),false);
        if(user.Allows("Archive.View")){var issued=db.Query("SELECT Id,DocumentNo,TemplateName,IssueDate,ProcessState FROM dbo.IssuedDocuments WHERE StudentId=@i ORDER BY Id DESC",("@i",id));var grid=Ui.Grid(issued,("DocumentNo","العدد"),("TemplateName","القالب"),("IssueDate","التاريخ"),("ProcessState","الحالة"));grid.MouseDoubleClick+=(_,_)=>Ui.Run(()=>{int doc=Db.Id(Ui.Selected(grid));w.Close();ArchivePage(null,null,null,doc);});Tab("الوثائق الصادرة",grid,false);}
        w.Content=root;w.ShowDialog();
    }
}
