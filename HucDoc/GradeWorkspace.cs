using System.Data;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using Microsoft.Data.SqlClient;

namespace HucDoc;
public partial class MainWindow
{
    sealed class GradeRow
    {
        public required DataRow Record {get;init;}
        public int Id=>(int)Record["Id"];
        public decimal? Original=>Record["Score"] is decimal d?d:null;
        public required string Text {get;set;}
        public string Stage=>Db.Str(Record["Stage"]);
        public string Semester=>Db.Str(Record["Semester"]);
    }
    // Modal, shared by student, graduate and issue pages, so the parent issue form stays alive.
    void GradeWorkspace(int sid,Action? onChanged=null)
    {
        user.Require("Students.View");
        bool editable=user.Allows("Students.Edit");
        var header=db.Query(@"SELECT COALESCE(g.NameAr,s.NameAr) NameAr,s.StudentNo,d.NameAr Department,
 s.AdmissionYear,s.Stage CurrentStage,d.Stages FROM dbo.Students s LEFT JOIN dbo.Graduates g ON g.StudentId=s.Id
 LEFT JOIN dbo.Departments d ON d.Id=s.DepartmentId WHERE s.Id=@i",("@i",sid)).AsEnumerable().SingleOrDefault()
            ??throw new InvalidOperationException("السجل غير موجود.");
        var w=Ui.Dialog("درجات الطالب • المراحل والكورسات",1450,920);
        var root=new DockPanel{Margin=new Thickness(14)};
        var top=new StackPanel();
        top.Children.Add(Ui.Text(Db.Str(header["NameAr"]),23,true));
        top.Children.Add(Ui.Text(Db.Str(header["Department"])+"  •  "+Db.Str(header["StudentNo"]),14));
        var toolbar=new WrapPanel{Margin=new Thickness(0,6,0,0)};
        var stage=Choices(new[]{new Choice(null,"كل المراحل")});stage.MinWidth=140;
        var layout=Choices(new[]{new Choice(4,"٤ جداول في العرض"),new Choice(6,"٦ جداول في العرض")},4);layout.MinWidth=165;
        toolbar.Children.Add(stage);toolbar.Children.Add(layout);
        var status=Ui.Text("",13,true);
        top.Children.Add(toolbar);top.Children.Add(status);
        var topCard=Ui.Card(top);DockPanel.SetDock(topCard,Dock.Top);root.Children.Add(topCard);
        var bottom=new WrapPanel();
        var back=Ui.Button("السابق",()=>{});var next=Ui.Button("التالي",()=>{});
        var pageLabel=Ui.Text("",14,true);pageLabel.Margin=new Thickness(10);
        bottom.Children.Add(back);bottom.Children.Add(pageLabel);bottom.Children.Add(next);
        DockPanel.SetDock(bottom,Dock.Bottom);root.Children.Add(bottom);
        var cards=new UniformGrid{Columns=2,VerticalAlignment=VerticalAlignment.Top};
        var scroll=new ScrollViewer{Content=cards,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
        root.Children.Add(scroll);
        List<GradeRow> rows=new();
        int page=0,maxPage=0;bool loading=false,changed=false;
        bool Dirty()=>rows.Any(r=>r.Text.Trim()!=GradeInput.Format(r.Original));
        void Status(){status.Text=$"{rows.Count} مادة  •  {rows.Count(r=>r.Text.Trim()!="")} درجة مدخلة  •  {rows.Count(r=>r.Text.Trim()!=GradeInput.Format(r.Original))} تغييرات غير محفوظة";}
        void Load()
        {
            loading=true;
            try
            {
                rows=db.Query("SELECT * FROM dbo.Courses WHERE StudentId=@i ORDER BY SortOrder,Id",("@i",sid)).AsEnumerable()
                    .Select(r=>new GradeRow{Record=r,Text=GradeInput.Format(r["Score"] is decimal d?d:null)}).ToList();
                var prev=stage.SelectedValue;
                var stages=rows.Select(r=>r.Stage).Concat(db.Query("SELECT DISTINCT p.Stage FROM dbo.Subjects p JOIN dbo.Students s ON s.DepartmentId=p.DepartmentId WHERE s.Id=@i",("@i",sid)).AsEnumerable().Select(r=>Db.Str(r["Stage"])))
                    .Where(x=>x!="").Distinct().OrderBy(GradeInput.Sort).ThenBy(x=>x).ToArray();
                stage.ItemsSource=new[]{new Choice(null,"كل المراحل")}.Concat(stages.Select(x=>new Choice(x,"المرحلة "+x))).ToList();
                stage.SelectedValue=prev;if(stage.SelectedIndex<0)stage.SelectedIndex=0;
            }
            finally{loading=false;}
            Render();
        }
        void Save()
        {
            user.Require("Students.Edit");
            var edits=rows.Select(r=>(Row:r,Score:GradeInput.Parse(r.Text))).Where(x=>x.Score!=x.Row.Original).ToList();
            if(edits.Count==0){Load();Ui.Info("لا توجد درجات متغيرة.");return;}
            using var c=db.Open();using var tx=c.BeginTransaction(IsolationLevel.Serializable);
            foreach(var (r,score) in edits)
            {
                using var cmd=Db.Command(c,@"UPDATE x SET Score=@v,GradeAr=gr.NameAr,GradeEn=gr.NameEn
 FROM dbo.Courses x OUTER APPLY(SELECT TOP(1) NameAr,NameEn FROM dbo.GradeScales WHERE Active=1 AND @v BETWEEN MinScore AND MaxScore ORDER BY MinScore DESC)gr
 WHERE x.Id=@id AND x.StudentId=@sid AND x.GradeRevision=@rev",tx,
                    ("@v",Db.Typed(SqlDbType.Decimal,score)),("@id",r.Id),("@sid",sid),("@rev",Db.Typed(SqlDbType.Binary,(byte[])r.Record["GradeRevision"],8)));
                if(cmd.ExecuteNonQuery()!=1)throw new InvalidOperationException("تغيرت المادة لدى موظف آخر: "+Db.Str(r.Record["NameAr"])+". لم تُحفظ أي تغييرات؛ أعد فتح الشاشة.");
            }
            Db.Audit(c,tx,user.Id,"Save grade sheet",sid+" • "+edits.Count+" changed scores");
            tx.Commit();changed=true;Load();Ui.Info("تم حفظ "+edits.Count+" درجة. لم يُعدّل معدل التخرج المعتمد تلقائياً.");
        }
        bool BeforeOther(){if(!Dirty())return true;Ui.Info("احفظ الدرجات أو أغلق النافذة أولاً حتى لا تضيع التعديلات.");return false;}
        string GroupName(string value,string noun)=>value==""?"غير محدد "+noun:noun+" "+value;
        void Render()
        {
            if(loading)return;
            var selected=stage.SelectedValue as string;
            int per=layout.SelectedValue is int n?n:4;
            var groups=rows.Where(r=>selected==null||r.Stage==selected).GroupBy(r=>(r.Stage,r.Semester))
                .OrderBy(g=>GradeInput.Sort(g.Key.Stage)).ThenBy(g=>g.Key.Stage).ThenBy(g=>GradeInput.Sort(g.Key.Semester)).ThenBy(g=>g.Key.Semester).ToList();
            maxPage=Math.Max(0,(groups.Count-1)/per);page=Math.Clamp(page,0,maxPage);
            cards.Columns=w.ActualWidth>0&&w.ActualWidth<1050?1:per==6&&w.ActualWidth>=1300?3:2;
            cards.Children.Clear();
            foreach(var group in groups.Skip(page*per).Take(per))
            {
                var p=new StackPanel();
                var title=Ui.Text(GroupName(group.Key.Stage,"المرحلة")+" • "+GroupName(group.Key.Semester,"الكورس"),16,true);
                p.Children.Add(title);
                p.Children.Add(Ui.Text(group.Count()+" مواد",12));
                Grid Line(){var g=new Grid();g.ColumnDefinitions.Add(new ColumnDefinition());g.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(54)});g.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(76)});return g;}
                void Cell(Grid g,UIElement element,int index){Grid.SetColumn(element,index);g.Children.Add(element);}
                var h=Line();Cell(h,Ui.Text("المادة",12,true),0);Cell(h,Ui.Text("الوحدات",11,true),1);Cell(h,Ui.Text("الدرجة",12,true),2);
                p.Children.Add(new Border{Child=h,Background=new SolidColorBrush(Color.FromRgb(244,244,246)),Padding=new Thickness(6)});
                foreach(var r in group)
                {
                    var line=Line();line.Margin=new Thickness(0,2,0,2);
                    var name=Ui.Text(Db.Str(r.Record["NameAr"]),13);name.VerticalAlignment=VerticalAlignment.Center;
                    name.ToolTip=Db.Str(r.Record["NameEn"])+" • "+Db.Str(r.Record["CourseCode"])+" • "+Db.Str(r.Record["AcademicYear"]);
                    Cell(line,name,0);
                    var unit=Ui.Text(Db.Str(r.Record["Credits"]),12);unit.VerticalAlignment=VerticalAlignment.Center;Cell(line,unit,1);
                    var box=new TextBox{Text=r.Text,IsReadOnly=!editable,FlowDirection=FlowDirection.LeftToRight,TextAlignment=TextAlignment.Center,MinHeight=35,Margin=new Thickness(2),Padding=new Thickness(3)};
                    box.TextChanged+=(_,_)=>{r.Text=box.Text;try{GradeInput.Parse(box.Text);box.ClearValue(Control.BorderBrushProperty);}catch{box.BorderBrush=Brushes.Crimson;}Status();};
                    box.GotKeyboardFocus+=(_,_)=>box.SelectAll();
                    box.PreviewKeyDown+=(_,e)=>{if(e.Key==System.Windows.Input.Key.Enter){e.Handled=true;box.MoveFocus(new System.Windows.Input.TraversalRequest(System.Windows.Input.FocusNavigationDirection.Next));}};
                    Cell(line,box,2);p.Children.Add(line);
                }
                var card=Ui.Card(p);card.Padding=new Thickness(12);card.Margin=new Thickness(5);card.VerticalAlignment=VerticalAlignment.Top;cards.Children.Add(card);
            }
            if(groups.Count==0)cards.Children.Add(Ui.Card(Ui.Text("لا توجد مواد لهذه المرحلة. استدعِ مواد القسم أو أضف مادة يدوياً.",16,true)));
            pageLabel.Text=$"صفحة {page+1} من {maxPage+1}";back.IsEnabled=page>0;next.IsEnabled=page<maxPage;Status();
        }
        back.Click+=(_,_)=>{if(page>0){page--;Render();scroll.ScrollToTop();}};
        next.Click+=(_,_)=>{if(page<maxPage){page++;Render();scroll.ScrollToTop();}};
        stage.SelectionChanged+=(_,_)=>{page=0;Render();};layout.SelectionChanged+=(_,_)=>{page=0;Render();};
        w.SizeChanged+=(_,_)=>{int cols=w.ActualWidth<1050?1:layout.SelectedValue is 6&&w.ActualWidth>=1300?3:2;if(cards.Columns!=cols)cards.Columns=cols;};
        if(editable)
        {
            toolbar.Children.Add(Ui.Button("استدعاء مواد القسم",()=>{
                if(!BeforeOther())return;
                var selected=stage.SelectedValue as string;
                if(!Ui.Confirm(selected==null?"إضافة المواد الناقصة من خطة جميع المراحل؟":"إضافة المواد الناقصة للمرحلة "+selected+"؟"))return;
                using var c=db.Open();using var tx=c.BeginTransaction(IsolationLevel.Serializable);
                using var cmd=Db.Command(c,@"INSERT dbo.Courses(StudentId,Stage,Semester,CourseCode,NameAr,NameEn,Credits,SortOrder)
 SELECT s.Id,p.Stage,p.Semester,p.CourseCode,p.NameAr,p.NameEn,p.Credits,p.SortOrder
 FROM dbo.Students s JOIN dbo.Subjects p ON p.DepartmentId=s.DepartmentId WHERE s.Id=@i AND (@stage IS NULL OR p.Stage=@stage)
 AND NOT EXISTS(SELECT 1 FROM dbo.Courses x WHERE x.StudentId=s.Id AND ISNULL(x.Stage,'')=ISNULL(p.Stage,'') AND ISNULL(x.Semester,'')=ISNULL(p.Semester,'')
 AND ((NULLIF(p.CourseCode,'') IS NOT NULL AND x.CourseCode=p.CourseCode) OR x.NameAr=p.NameAr))",tx,("@i",sid),("@stage",selected));
                int count=cmd.ExecuteNonQuery();Db.Audit(c,tx,user.Id,"Load subjects",sid+" • "+count);tx.Commit();changed|=count>0;Load();Ui.Info("تمت إضافة "+count+" مادة.");
            }));
            toolbar.Children.Add(Ui.Button("+ مادة يدوية",()=>{
                if(!BeforeOther())return;
                var values=Forms.Edit(db,Catalogs.Courses(sid),new Dictionary<string,object?>{["Stage"]=stage.SelectedValue,["SortOrder"]=rows.Count==0?1:rows.Max(r=>Convert.ToInt32(r.Record["SortOrder"]))+1});
                if(values==null)return;values["StudentId"]=sid;Forms.Save(db,user,Catalogs.Courses(sid),values,null);changed=true;Load();
            }));
            bottom.Children.Add(Ui.Button("حفظ جميع الدرجات",Save,true));
        }
        toolbar.Children.Add(Ui.Button("تحديث",()=>{if(BeforeOther())Load();}));
        toolbar.Children.Add(Ui.Button("تفاصيل المواد / Excel",()=>{
            if(!BeforeOther())return;
            var details=db.Query(Catalogs.Courses(sid).Query);
            var dialog=Ui.Dialog("تفاصيل المواد",1080,710);
            var g=Ui.Grid(details,Catalogs.Courses(sid).Columns);var bar=new WrapPanel();
            void Reload(){dialog.Close();changed=true;Load();}
            CourseActions(bar,sid,Reload);
            if(editable)bar.Children.Add(Ui.Button("تعديل تفاصيل المحدد",()=>{
                var r=Ui.Selected(g);var map=Forms.Edit(db,Catalogs.Courses(sid),Db.ToMap(r.Row));if(map==null)return;
                map["OriginalGradeRevision"]=r["GradeRevision"];Forms.Save(db,user,Catalogs.Courses(sid),map,Db.Id(r));Reload();
            }));
            if(user.Allows("Students.Delete"))bar.Children.Add(Ui.Button("حذف المحدد",()=>{if(Ui.Confirm("حذف المادة المحددة؟")){Forms.Delete(db,user,Catalogs.Courses(sid),Db.Id(Ui.Selected(g)));Reload();}}));
            bar.Children.Add(Ui.Button("Excel",()=>ExportGrid(g,Catalogs.Courses(sid).Columns,"Grades")));
            dialog.Content=TableLayout(g,details,bar);dialog.ShowDialog();
        }));
        bottom.Children.Add(Ui.Button("إغلاق",()=>w.Close()));
        w.Closing+=(_,e)=>{if(Dirty()&&!Ui.Confirm("إغلاق دون حفظ الدرجات المتغيرة؟"))e.Cancel=true;};
        w.Content=root;Load();w.ShowDialog();if(changed)onChanged?.Invoke();
    }
}
