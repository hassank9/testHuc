using System.Data;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Data;
using System.Globalization;
using HucDoc.ViewModels;
using Microsoft.Win32;
namespace HucDoc;
public partial class MainWindow : Window
{
    readonly Db db; readonly UserSession user; readonly ShellViewModel vm = new(); readonly Dictionary<string, Button> navButtons = new();
    public bool LoggedOut
    {
        get; private set;
    }
    public MainWindow(Db db, UserSession user)
    {
        InitializeComponent();
        this.db = db;
        this.user = user;
        RefreshBranding();
        DataContext = vm;
        UserInfo.Text = user.Name + "  •  " + user.RoleLabel;
        Group("مساحة العمل");
        NavItem("لوحة التحكم", "◈", Dashboard);
        NavItem("الاتصال بالسيرفر", "↔", ServerPage);
        if (user.Allows("Students.View"))
        {
            NavItem("الطلبة", "♙", () => CatalogPage(Catalogs.Students));
            NavItem("الخريجون", "✓", GraduatesPage);
        }
        if (user.Allows("Orders.Edit"))
            NavItem("الأوامر الجامعية", "▤", () => OrdersPage(null));
        if (user.Allows("Issue.Create"))
            NavItem("إصدار وثيقة", "＋", IssuePage);
        if (user.Allows("Issue.Create") || user.Allows("Issue.Review") || user.Allows("Issue.Approve"))
            NavItem("معاملات الوثائق", "▤", RequestsPage);
        if (user.Allows("Issue.Batch"))
            NavItem("إصدار جماعي", "▤", BatchPage);
        if (user.Allows("Archive.View"))
            NavItem("أرشيف الوثائق", "▣", ArchivePage);
        if (user.Allows("Reports.View"))
            NavItem("التقارير", "▥", ReportsPage);
        Group("إدارة الوثائق");
        if (user.Allows("Templates.View") || user.Allows("Templates.Edit"))
            NavItem("القوالب", "▧", TemplatesPage);
        if (user.Allows("Templates.Edit"))
        {
            NavItem("أنواع الوثائق", "▦", () => CatalogPage(Catalogs.DocumentTypes));
            NavItem("مكتبة المتغيرات", "{ }", VariablesPage);
            NavItem("قواعد الصياغة", "Aa", () => CatalogPage(Catalogs.GenderRules));
        }
        if (user.Allows("Signers.Manage"))
            NavItem("المخولون بالتوقيع", "✎", () => CatalogPage(Catalogs.Signatories));
        Group("الإدارة");
        if (user.Allows("References.Manage"))
            NavItem("الجداول المرجعية", "▦", ReferencesPage);
        if (user.Allows("Users.Manage"))
        {
            NavItem("المستخدمون", "♙", UsersPage);
            NavItem("الأدوار والصلاحيات", "◇", RolesPage);
        }
        if (user.Allows("Audit.View"))
            NavItem("سجل النشاطات", "☷", AuditPage);
        if (user.Allows("Settings.Manage") || user.Allows("Backup.Run") || user.Allows("Backup.Restore"))
            NavItem("الإعدادات والنسخ", "⚙", SettingsPage);
        SelectNav("لوحة التحكم");
        Dashboard();
    }
    void Group(string text)
    {
        Nav.Children.Add(new TextBlock { Text = text, Foreground = new SolidColorBrush(Color.FromRgb(129, 133, 139)), FontSize = 11, Margin = new Thickness(10, 16, 5, 5) });
    }
    void NavItem(string title, string icon, Action action)
    {
        var text = new StackPanel { Orientation = Orientation.Horizontal };
        text.Children.Add(new TextBlock { Text = icon, Width = 27, FontSize = 15, Foreground = new SolidColorBrush(Color.FromRgb(217, 31, 60)), VerticalAlignment = VerticalAlignment.Center });
        text.Children.Add(new TextBlock { Text = title, VerticalAlignment = VerticalAlignment.Center });
        var b = Ui.Button(title, () => { SelectNav(title); action(); });
        b.Content = text;
        b.Background = Brushes.Transparent;
        b.Foreground = new SolidColorBrush(Color.FromRgb(66, 71, 80));
        b.HorizontalContentAlignment = HorizontalAlignment.Left;
        b.BorderThickness = new Thickness(0);
        b.Margin = new Thickness(0, 1, 0, 1);
        b.Padding = new Thickness(10, 9, 10, 9);
        navButtons[title] = b;
        Nav.Children.Add(b);
    }
    void SelectNav(string selected)
    {
        vm.Selected = selected;
        foreach (var (key, b) in navButtons) { b.Background = key == selected ? (Brush)Application.Current.FindResource("SoftAccent") : Brushes.Transparent; b.Foreground = key == selected ? (Brush)Application.Current.FindResource("Accent") : new SolidColorBrush(Color.FromRgb(66,71,80)); }
    }
    void Logout_Click(object sender, RoutedEventArgs e)
    {
        db.Audit(user.Id, "Logout", "");
        LoggedOut = true;
        Close();
    }
    void Show(string title, string subtitle, UIElement body)
    {
        vm.Title = title;
        vm.Subtitle = subtitle;
        PageBody.Content = body;
        vm.Status = "HucDoc 6.5  •  " + DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
    }
    static TextBlock CountText(string text, double size = 32)
    {
        var t = Ui.Text(text, size, true);
        t.FlowDirection = FlowDirection.RightToLeft;
        System.Windows.Media.NumberSubstitution.SetSubstitution(t, NumberSubstitutionMethod.European);
        return t;
    }
    void Dashboard()
    {
        var stack=new StackPanel();var today=DateTime.Today;
        var from=new DatePicker{SelectedDate=new DateTime(today.Year,today.Month,1),Width=145};
        var to=new DatePicker{SelectedDate=today,Width=145};
        var department=Choices(new[]{new Choice(null,"كل الأقسام")}.Concat(LookupChoices(db.Query("SELECT Id,NameAr Label FROM dbo.Departments ORDER BY NameAr"),optional:false)));department.Width=200;
        var kind=Choices(new[]{new Choice(null,"كل أنواع الوثائق")}.Concat(LookupChoices(db.Query("SELECT Id,NameAr Label FROM dbo.DocumentTypes ORDER BY NameAr"),optional:false)));kind.Width=200;
        var filters=new WrapPanel();void Field(string caption,Control ctl){var p=new StackPanel{Margin=new Thickness(4)};Ui.Label(p,caption,ctl);filters.Children.Add(p);}
        Field("من تاريخ",from);Field("إلى تاريخ",to);Field("القسم العلمي",department);Field("نوع الوثيقة",kind);
        var content=new StackPanel();
        bool students=user.Allows("Students.View"),reports=user.Allows("Reports.View")||user.Allows("Archive.View"),archive=user.Allows("Archive.View");
        void Draw()
        {
            if(from.SelectedDate is not DateTime f||to.SelectedDate is not DateTime t||f>t)throw new ArgumentException("حدد فترة زمنية صحيحة.");
            var args=new (string,object?)[]{("@f",f.Date),("@t",t.Date),("@dep",Db.Typed(SqlDbType.Int,department.SelectedValue)),("@type",Db.Typed(SqlDbType.Int,kind.SelectedValue))};
            const string where=" WHERE IssueDate>=@f AND IssueDate<=@t AND Status=N'Issued' AND (@dep IS NULL OR DepartmentId=@dep) AND (@type IS NULL OR DocumentTypeId=@type)";
            content.Children.Clear();
            var metrics=new System.Windows.Controls.Primitives.UniformGrid{Columns=4};
            void Metric(string label,string note,object? n,Color color,Action? click=null)
            {var p=new StackPanel();p.Children.Add(Ui.Text(label,14,true));var v=CountText(Db.Str(n),37);v.Foreground=new SolidColorBrush(color);p.Children.Add(v);p.Children.Add(Ui.Text(note,12));var card=Ui.Card(p);card.Margin=new Thickness(4);if(click!=null){card.Cursor=System.Windows.Input.Cursors.Hand;card.MouseLeftButtonUp+=(_,_)=>Ui.Run(click);card.ToolTip="فتح السجلات";}metrics.Children.Add(card);}
            if(students){Metric("الطلبة الحاليون","حسب القسم",db.Scalar("SELECT COUNT(*) FROM dbo.Students s WHERE Active=1 AND (@dep IS NULL OR s.DepartmentId=@dep) AND NOT EXISTS(SELECT 1 FROM dbo.Graduates g WHERE g.StudentId=s.Id)",args),Color.FromRgb(37,99,171),()=>CatalogPage(Catalogs.Students));Metric("الخريجون","حسب القسم",db.Scalar("SELECT COUNT(*) FROM dbo.Graduates WHERE (@dep IS NULL OR DepartmentId=@dep)",args),Color.FromRgb(20,127,98),GraduatesPage);}
            if(reports)Metric("الوثائق الصادرة","خلال الفترة المختارة",db.Scalar("SELECT COUNT(*) FROM dbo.IssuedDocuments"+where,args),Color.FromRgb(217,31,60),archive?()=>ArchivePage(f,t,department.SelectedValue as int?,null,kind.SelectedValue as int?):null);
            if(user.Allows("Templates.View")||user.Allows("Templates.Edit"))Metric("القوالب النشطة","حسب نوع الوثيقة",db.Scalar("SELECT COUNT(*) FROM dbo.Templates WHERE Active=1 AND Removed=0 AND (@type IS NULL OR DocumentTypeId=@type)",args),Color.FromRgb(118,80,172),TemplatesPage);
            content.Children.Add(metrics);
            if(reports)
            {
                var charts=new Grid{Margin=new Thickness(4)};charts.ColumnDefinitions.Add(new ColumnDefinition());charts.ColumnDefinitions.Add(new ColumnDefinition());
                void Chart(string title,string key,string label,ComboBox selector,int index)
                {var panel=new StackPanel();panel.Children.Add(Ui.Text(title,18,true));
                    // Both SQL fragments below are fixed application identifiers, never user input.
                    var dt=db.Query("SELECT "+key+" K,COALESCE(MAX("+label+"),N'غير مصنف') Label,COUNT(*) N FROM dbo.IssuedDocuments"+where+" GROUP BY "+key+" ORDER BY N DESC",args);
                    int max=dt.Rows.Count==0?1:dt.AsEnumerable().Max(r=>Convert.ToInt32(r["N"]));
                    if(dt.Rows.Count==0)panel.Children.Add(Ui.Text("لا توجد وثائق ضمن الفترة."));
                    foreach(DataRow r in dt.Rows){var bar=new StackPanel();var labelRow=new DockPanel();var n=CountText(Db.Str(r["N"]),13);DockPanel.SetDock(n,Dock.Right);labelRow.Children.Add(n);labelRow.Children.Add(Ui.Text(Db.Str(r["Label"]),13,true));bar.Children.Add(labelRow);var progress=new ProgressBar{Minimum=0,Maximum=max,Value=Convert.ToDouble(r["N"]),Height=10,Foreground=new SolidColorBrush(index==0?Color.FromRgb(217,31,60):Color.FromRgb(37,99,171)),Margin=new Thickness(0,2,0,5)};bar.Children.Add(progress);
                        var btn=Ui.Button("",()=>{if(r["K"] is int id){selector.SelectedValue=id;Draw();}});btn.Content=bar;btn.HorizontalContentAlignment=HorizontalAlignment.Stretch;btn.Background=Brushes.Transparent;btn.BorderThickness=new Thickness(0);btn.Padding=new Thickness(5);btn.IsEnabled=r["K"] is int;panel.Children.Add(btn);}
                    var card=Ui.Card(panel);card.Margin=new Thickness(4);Grid.SetColumn(card,index);charts.Children.Add(card);}
                Chart("حسب نوع الوثيقة","DocumentTypeId","DocumentTypeName",kind,0);Chart("حسب القسم العلمي","DepartmentId","DepartmentName",department,1);content.Children.Add(charts);
                if(archive){var latest=new StackPanel();latest.Children.Add(Ui.Text("أحدث الوثائق ضمن الاختيار",19,true));var data=db.Query("SELECT TOP(15) Id,DocumentNo,StudentName,TemplateName,DepartmentName,IssueDate,ProcessState FROM dbo.IssuedDocuments"+where+" ORDER BY Id DESC",args);
                    if(data.Rows.Count==0)latest.Children.Add(Ui.Text("لا توجد نتائج."));
                    else{var grid=Ui.Grid(data,("DocumentNo","العدد"),("StudentName","الاسم"),("TemplateName","القالب"),("DepartmentName","القسم"),("IssueDate","التاريخ"),("ProcessState","الحالة"));grid.Height=350;grid.MouseDoubleClick+=(_,_)=>Ui.Run(()=>ArchivePage(null,null,null,Db.Id(Ui.Selected(grid))));latest.Children.Add(grid);}
                    latest.Children.Add(Ui.Button("فتح الأرشيف",()=>ArchivePage(f,t,department.SelectedValue as int?,null,kind.SelectedValue as int?)));content.Children.Add(Ui.Card(latest));}
            }
        }
        filters.Children.Add(Ui.Button("تطبيق",Draw,true));filters.Children.Add(Ui.Button("اليوم",()=>{from.SelectedDate=today;to.SelectedDate=today;Draw();}));filters.Children.Add(Ui.Button("هذا الشهر",()=>{from.SelectedDate=new DateTime(today.Year,today.Month,1);to.SelectedDate=today;Draw();}));filters.Children.Add(Ui.Button("إعادة ضبط",()=>{department.SelectedIndex=kind.SelectedIndex=0;from.SelectedDate=new DateTime(today.Year,today.Month,1);to.SelectedDate=today;Draw();}));
        var welcome=new DockPanel();var quick=new WrapPanel();if(user.Allows("Issue.Create"))quick.Children.Add(Ui.Button("+ إصدار وثيقة",IssuePage,true));if(user.Allows("Templates.View")||user.Allows("Templates.Edit"))quick.Children.Add(Ui.Button("القوالب",TemplatesPage));DockPanel.SetDock(quick,Dock.Right);welcome.Children.Add(quick);welcome.Children.Add(Ui.Text("مرحباً، "+user.Name,24,true));
        stack.Children.Add(Ui.Card(welcome));stack.Children.Add(Ui.Card(filters));stack.Children.Add(content);Draw();
        Show("لوحة التحكم","متابعة التسجيل والوثائق",new ScrollViewer{Content=stack,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
    }
    static DockPanel TableLayout(DataGrid grid, DataTable data, WrapPanel actions)
    {
        var dock = new DockPanel();
        var top = new StackPanel();
        var vm = new GridViewModel(data);
        var search = Ui.Input();
        search.ToolTip = "البحث في جميع الحقول";
        search.SetBinding(TextBox.TextProperty, new Binding(nameof(GridViewModel.Search)) { Source = vm, UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged });
        grid.SetBinding(ItemsControl.ItemsSourceProperty, new Binding(nameof(GridViewModel.Rows)) { Source = vm });
        var header = new Grid();
        header.ColumnDefinitions.Add(new ColumnDefinition());
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var counter = Ui.Text("", 13);
        counter.SetBinding(TextBlock.TextProperty, new Binding(nameof(GridViewModel.Count)) { Source = vm, StringFormat = "عدد النتائج: {0}" });
        Grid.SetColumn(counter, 1);
        header.Children.Add(Ui.Text("بحث وتصفية السجلات", 16, true));
        header.Children.Add(counter);
        top.Children.Add(header);
        top.Children.Add(search);
        var filters = new WrapPanel();
        foreach(var (key, label) in new (string,string)[]{("Department","القسم"),("StudyType","الدراسة"),("Study","الدراسة"),("Stage","المرحلة"),("StudentState","الحالة"),("GraduationYear","التخرج"),("AdmissionYear","القبول"),("ExamRound","الدور"),("StatusLabel","الحالة")})
        {
            if (!data.Columns.Contains(key)) continue;
            var values = data.AsEnumerable().Select(r=>Db.Str(r[key])).Where(v=>v!="").Distinct().OrderBy(v=>v).ToList();
            if(values.Count==0) continue;
            var choices = new List<Choice>{new(null,"كل "+label)};
            choices.AddRange(values.Select(v=>new Choice(v,v)));
            var combo = new ComboBox{Width=145,Margin=new Thickness(0,0,8,8),ItemsSource=choices,DisplayMemberPath="Label",SelectedValuePath="Value",SelectedIndex=0};
            combo.SelectionChanged += (_,_)=>vm.Filter(key,combo.SelectedValue as string);
            filters.Children.Add(combo);
        }
        top.Children.Add(filters);
        top.Children.Add(actions);
        var card=Ui.Card(top);
        DockPanel.SetDock(card, Dock.Top);
        dock.Children.Add(card);
        var table=Ui.Card(grid);
        table.Padding=new Thickness(0);
        dock.Children.Add(table);
        return dock;
    }
    void ReferencesPage()
    {
        user.Require("References.Manage");
        var p = new StackPanel();
        p.Children.Add(Ui.Text("الجداول الأساسية", 21, true));
        var a = new WrapPanel();
        a.Children.Add(Ui.Button("الأقسام", () => CatalogPage(Catalogs.Departments), true));
        a.Children.Add(Ui.Button("المحافظات", () => CatalogPage(Catalogs.Provinces), true));
        a.Children.Add(Ui.Button("التقديرات", () => CatalogPage(Catalogs.GradeScales), true));
        p.Children.Add(Ui.Card(a));
        p.Children.Add(Ui.Text("الجداول القابلة للتوسعة", 21, true));
        a.Children.Add(Ui.Button("القيم العامة", () => CatalogPage(Catalogs.GeneralFields)));
        a.Children.Add(Ui.Button("المدققون", () => CatalogPage(Catalogs.Auditors)));
        var tables = new System.Windows.Controls.Primitives.UniformGrid { Columns = 3 };
        foreach (DataRow r in db.Query("SELECT t.Id,t.NameAr,t.NameEn,t.Active,(SELECT COUNT(*) FROM dbo.ReferenceValues v WHERE v.TableId=t.Id) N FROM dbo.ReferenceTables t ORDER BY t.Id").Rows)
        {
            int id = (int)r["Id"];
            string name = Db.Str(r["NameAr"]);
            var item = new StackPanel();
            item.Children.Add(Ui.Text(name, 18, true));
            item.Children.Add(Ui.Text(Db.Str(r["NameEn"]) + " • " + Db.Str(r["N"]) + " قيمة", 13));
            item.Children.Add(Ui.Button("إدارة القيم", () => CatalogPage(Catalogs.ReferenceValues(id, name), referenceId: id)));
            tables.Children.Add(Ui.Card(item));
        }
        p.Children.Add(tables);
        p.Children.Add(Ui.Button("تعريف جدول مرجعي جديد / تعديل التعريفات", () => CatalogPage(Catalogs.ReferenceTables), true));
        Show("الجداول المرجعية", "إدارة البيانات بالعربية والإنجليزية وربطها ديناميكياً", new ScrollViewer { Content = p, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
    }
    void CatalogPage(Catalog catalog, int? studentId = null, int? referenceId = null)
    {
        if (catalog.Table is "Students" or "Courses")
            user.Require("Students.View");
        else
            user.Require(Forms.Permission(catalog));
        var data = db.Query(catalog.Query);
        var grid = Ui.Grid(data, catalog.Columns);
        var actions = new WrapPanel();
        void Reload() => CatalogPage(catalog, studentId, referenceId);
        if (user.Allows(Forms.Permission(catalog)))
        {
            actions.Children.Add(Ui.Button("+ إضافة", () => { var map = Forms.Edit(db, catalog, null); if (map == null) return; if (studentId.HasValue) map["StudentId"] = studentId.Value; if (referenceId.HasValue) map["TableId"] = referenceId.Value; Forms.Save(db, user, catalog, map, null); Reload(); }, true));
            actions.Children.Add(Ui.Button("تعديل المحدد", () => { var line = Ui.Selected(grid); var map = Forms.Edit(db, catalog, Db.ToMap(line.Row)); if (map == null) return; if (catalog.Table == "ReferenceTables" && (int)line["Id"] <= 6 && Db.Str(map["Code"]) != Db.Str(line["Code"])) throw new InvalidOperationException("لا يمكن تغيير رمز جدول أساسي."); if (catalog.Table == "Students" && line["RowVersion"] is byte[] oldVersion) map["OriginalRowVersion"] = oldVersion; if(catalog.Table=="Courses")map["OriginalGradeRevision"]=line["GradeRevision"]; Forms.Save(db, user, catalog, map, Db.Id(line)); Reload(); }));
        }
        if (user.Allows(catalog.Table is "Students" or "Courses" ? "Students.Delete" : Forms.Permission(catalog)))
            actions.Children.Add(Ui.Button("حذف", () => { var id = Db.Id(Ui.Selected(grid)); if (catalog.Table == "ReferenceTables" && id <= 6) throw new InvalidOperationException("لا يمكن حذف جدول أساسي."); if (Ui.Confirm("حذف السجل؟ يمنع SQL حذف السجل المرتبط ببيانات أخرى.")) { Forms.Delete(db, user, catalog, id); Reload(); } }));
        if (catalog.Table == "Courses" && studentId is int owner)
            CourseActions(actions, owner, Reload);
        if (catalog.Table == "Departments" && user.Allows("References.Manage"))
            actions.Children.Add(Ui.Button("مواد القسم", () => CatalogPage(Catalogs.Subjects(Db.Id(Ui.Selected(grid))))));
        if (catalog.Table == "Students")
        {
            grid.SelectionMode = DataGridSelectionMode.Extended;
            int[] SelectedIds() => grid.SelectedItems.Cast<DataRowView>().Select(Db.Id).Distinct().OrderBy(i => i).ToArray();
            if (user.Allows("Graduates.Approve"))
                actions.Children.Add(Ui.Button("ترحيل المحددين إلى الخريجين", () => Promote(SelectedIds(), Reload), true));
            actions.Children.Add(Ui.Button("فتح ملف الطالب",()=>StudentProfile(Db.Id(Ui.Selected(grid)),Reload),true));
            grid.MouseDoubleClick+=(_,_)=>Ui.Run(()=>StudentProfile(Db.Id(Ui.Selected(grid)),Reload));
            if (user.Allows("Orders.Edit")) actions.Children.Add(Ui.Button("ربط أمر للمحددين",()=>OrdersPage(SelectedIds())));
            if (user.Allows("Students.Import"))
                actions.Children.Add(Ui.Button("استيراد Excel", () => { ImportStudents(); Reload(); }));
        }
        if (catalog.Table == "ReferenceTables")
            actions.Children.Add(Ui.Button("إدارة قيم الجدول", () => { var selected = Ui.Selected(grid); CatalogPage(Catalogs.ReferenceValues(Db.Id(selected), Db.Str(selected["NameAr"])), referenceId: Db.Id(selected)); }));
        if (studentId.HasValue)
            actions.Children.Add(Ui.Button("رجوع للطلبة", () => CatalogPage(Catalogs.Students)));
        if (referenceId.HasValue || catalog.Table is "ReferenceTables" or "Departments" or "Provinces" or "GradeScales")
            actions.Children.Add(Ui.Button("رجوع للجداول", ReferencesPage));
        actions.Children.Add(Ui.Button("تحديث", Reload));
        actions.Children.Add(Ui.Button("Excel", () => ExportGrid(grid, catalog.Columns, catalog.Title)));
        Show(catalog.Title, "إدارة السجلات والبحث والتصفية", TableLayout(grid, data, actions));
    }
    static void ExportGrid(DataGrid grid, (string Key, string Label)[] columns, string caption)
    {
        var save = new SaveFileDialog { Filter = "Excel workbook|*.xlsx", FileName = "HucDoc_export.xlsx" };
        if (save.ShowDialog() != true)
            return;
        ExcelFiles.Write(save.FileName, columns.Select(c => c.Label).ToArray(), grid.Items.OfType<DataRowView>().Select(r => columns.Select(c => Db.Str(r[c.Key])).ToArray()));
        Ui.Info("تم تصدير Excel.");
    }
    static void ExportCsv(DataGrid grid, (string Key, string Label)[] columns) => ExportGrid(grid, columns, "HucDoc");
}
