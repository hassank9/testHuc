using System.Data;
using System.IO;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using System.Diagnostics;
using System.Windows.Media;
using System.Windows.Media.Effects;
namespace HucDoc;
public partial class MainWindow
{
    void TemplatesPage()
    {
        if (!user.Allows("Templates.View") && !user.Allows("Templates.Edit"))
            throw new InvalidOperationException("لا توجد صلاحية القوالب.");
        TemplateGallery(false, null);
    }
    void TemplateGallery(bool issueMode, int? studentId)
    {
        if (issueMode)
            user.Require("Issue.Create");
        bool canManage=user.Allows("Templates.Edit");
        bool? isGraduate=studentId is int personId?Convert.ToInt32(db.Scalar("SELECT COUNT(*) FROM dbo.Graduates WHERE StudentId=@i",("@i",personId)))>0:null;
        var table = db.Query("SELECT t.Id,t.Name,t.Language,t.OriginalName,t.Active,t.VersionNo,t.DocumentTypeId,d.NameAr TypeName,ISNULL(d.Active,1) TypeActive,(SELECT COUNT(*) FROM dbo.TemplateVariables v WHERE v.TemplateId=t.Id) Fields,t.CreatedAt,t.Audience,t.PersonScope,(SELECT COUNT(*) FROM dbo.IssuedDocuments a WHERE a.TemplateId=t.Id) Uses,(SELECT COUNT(*) FROM dbo.Favourites f WHERE f.TemplateId=t.Id AND f.UserId=@u) Fav FROM dbo.Templates t LEFT JOIN dbo.DocumentTypes d ON d.Id=t.DocumentTypeId WHERE t.Removed=0 ORDER BY Fav DESC,t.Id DESC", ("@u", user.Id));
        var root = new DockPanel();
        var top = new StackPanel();
        var filters = new WrapPanel();
        var search = Ui.Input();
        search.Width = 300;
        search.Margin = new Thickness(4);
        search.ToolTip = "اسم القالب أو النوع أو اسم الملف";
        filters.Children.Add(search);
        var categories = Choices(new[]{new Choice(null,"كل الأنواع")}.Concat(LookupChoices(db.Query("SELECT Id,NameAr Label FROM dbo.DocumentTypes ORDER BY NameAr"),optional:false)));
        categories.Width = 200;
        categories.Margin = new Thickness(4);
        filters.Children.Add(categories);
        var language = Choices(new[] { new Choice(null, "كل اللغات"), new Choice("ar", "العربية"), new Choice("en", "الإنجليزية"), new Choice("bi", "ثنائية اللغة") });
        language.Width = 155;
        language.Margin = new Thickness(4);
        filters.Children.Add(language);
        var scopeFilter=Choices(new[]{new Choice(null,"كل الفئات"),new Choice("Students","الطلبة فقط"),new Choice("Graduates","الخريجون فقط"),new Choice("All","مشتركة")});
        scopeFilter.Width=160;filters.Children.Add(scopeFilter);
        var format=Choices(new[]{new Choice(null,"كل الصيغ"),new Choice(".docx","Word"),new Choice(".xlsx","Excel")});format.Width=135;filters.Children.Add(format);
        var own=new CheckBox{Content="قوالبي المستوردة فقط",VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(8)};filters.Children.Add(own);
        var favourite=new CheckBox{Content="المفضلة فقط",VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(8)};filters.Children.Add(favourite);
        if (!issueMode && canManage)
            filters.Children.Add(Ui.Button("+ استيراد قالب", () => ImportTemplate(null), true));
        if(issueMode&&canManage)filters.Children.Add(Ui.Button("إدارة القوالب",TemplatesPage));
        if (!issueMode && user.Admin)
            filters.Children.Add(Ui.Button("المحذوفات", () =>
            {
                var w = Ui.Dialog("استعادة قالب", 540, 270);
                var p = new StackPanel();
                var removed = Choices(LookupChoices(db.Query("SELECT Id,Name Label FROM dbo.Templates WHERE Removed=1")));
                Ui.Label(p, "القالب", removed);
                Ui.SetDialog(w, p, "استعادة كقالب معطل", () => { if (removed.SelectedValue is not int i) throw new ArgumentException("اختر قالباً."); db.Exec("UPDATE dbo.Templates SET Removed=0 WHERE Id=@i", ("@i", i)); db.Audit(user.Id, "Restore template", i.ToString()); });
                if (w.ShowDialog() == true)
                    TemplatesPage();
            }));
        filters.Children.Add(Ui.Button("تحديث", () => TemplateGallery(issueMode, studentId)));
        top.Children.Add(filters);
        var counter = Ui.Text("", 13, true);
        top.Children.Add(counter);
        if(canManage)top.Children.Add(Ui.Text("القالب المعطّل لا يصدر وثائق حتى تفعيله. القوالب المرتبطة سابقاً يمكن تفعيلها مباشرة دون إعادة استيراد أو ربط.",12));
        DockPanel.SetDock(top, Dock.Top);
        var filterCard=Ui.Card(top); DockPanel.SetDock(filterCard,Dock.Top);root.Children.Add(filterCard);
        var cards = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
        root.Children.Add(new ScrollViewer { Content = cards, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled });
        void Refresh()
        {
            cards.Children.Clear();
            int count = 0;
            foreach (DataRowView row in table.DefaultView)
            {
                var active = Convert.ToBoolean(row["Active"]);
                bool typeActive=Convert.ToBoolean(row["TypeActive"]);
                // Editors can fix and activate templates directly at the point of issuance.
                // Ordinary issuing employees see only published usable templates.
                if(issueMode&&!canManage&&(!active||!typeActive))continue;
                bool excel=Path.GetExtension(Db.Str(row["OriginalName"])).Equals(".xlsx",StringComparison.OrdinalIgnoreCase);
                if(format.SelectedValue is string ext&&!Path.GetExtension(Db.Str(row["OriginalName"])).Equals(ext,StringComparison.OrdinalIgnoreCase))continue;
                if(favourite.IsChecked==true&&Db.Str(row["Fav"])!="1")continue;
                if(own.IsChecked==true&&Db.Str(row["OriginalName"]).StartsWith("DEMO_",StringComparison.OrdinalIgnoreCase))continue;
                if(scopeFilter.SelectedValue is string scope && Db.Str(row["PersonScope"])!=scope)continue;
                if(issueMode && isGraduate is bool grad && !DocumentPolicy.AllowsPerson(Db.Str(row["PersonScope"]),grad))continue;
                if (categories.SelectedValue is int typeId && !Equals(row["DocumentTypeId"], typeId))
                    continue;
                if (language.SelectedValue is string lang && Db.Str(row["Language"]) != lang)
                    continue;
                var hay = Db.Str(row["Name"]) + " " + Db.Str(row["TypeName"]) + " " + Db.Str(row["OriginalName"]);
                if (!hay.Contains(search.Text.Trim(), StringComparison.CurrentCultureIgnoreCase))
                    continue;
                int id = Db.Id(row);
                count++;
                var p = new StackPanel();
                var tone=excel?Color.FromRgb(26,116,75):Color.FromRgb(37,99,171);
                var tint=excel?Color.FromRgb(229,246,237):Color.FromRgb(232,242,255);
                var toneBrush=new SolidColorBrush(tone);
                var head=new DockPanel{LastChildFill=true,Margin=new Thickness(0,0,0,8)};
                var icon=new Border{Background=new SolidColorBrush(tint),CornerRadius=new CornerRadius(10),Width=48,Height=48,Margin=new Thickness(0,0,10,0),Child=new TextBlock{Text=excel?"X":"W",FontSize=27,FontWeight=FontWeights.Bold,Foreground=toneBrush,VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center}};
                DockPanel.SetDock(icon,Dock.Left);head.Children.Add(icon);
                var star=Ui.Button(Db.Str(row["Fav"])=="1"?"★":"☆",()=>{db.Exec("IF EXISTS(SELECT 1 FROM dbo.Favourites WHERE UserId=@u AND TemplateId=@i) DELETE dbo.Favourites WHERE UserId=@u AND TemplateId=@i ELSE INSERT dbo.Favourites VALUES(@u,@i)",("@u",user.Id),("@i",id));row["Fav"]=Db.Str(row["Fav"])=="1"?0:1;Refresh();});
                star.ToolTip="إضافة أو إزالة من المفضلة";star.Foreground=Brushes.DarkGoldenrod;star.Padding=new Thickness(8,4,8,4);star.MinHeight=32;DockPanel.SetDock(star,Dock.Right);head.Children.Add(star);
                var kind=Ui.Text(excel?"Excel • XLSX":"Word • DOCX",12,true);kind.Foreground=toneBrush;kind.VerticalAlignment=VerticalAlignment.Center;head.Children.Add(kind);p.Children.Add(head);
                var title=Ui.Text(Db.Str(row["Name"]),17,true);title.Height=54;title.TextTrimming=TextTrimming.CharacterEllipsis;title.ToolTip=Db.Str(row["Name"]);p.Children.Add(title);
                p.Children.Add(Ui.Text(Db.Str(row["TypeName"])+" • "+LanguageLabel(Db.Str(row["Language"])),13));
                p.Children.Add(Ui.Text(DocumentPolicy.ScopeLabel(Db.Str(row["PersonScope"]))+" • "+(Db.Str(row["Audience"]) switch{"Male"=>"مذكر","Female"=>"مؤنث",_=>"للجنسين"}),12));
                var availability=Ui.Text(!typeActive?"نوع الوثيقة معطّل":active?"●  جاهز للإصدار":"○  غير مفعّل",12,true);
                availability.Foreground=active&&typeActive?Brushes.SeaGreen:Brushes.DarkOrange;p.Children.Add(availability);
                var metrics=Ui.Text($"إصدار {row["VersionNo"]}     |     {row["Fields"]} حقل     |     {row["Uses"]} استخدام",12);
                metrics.Foreground=Brushes.DimGray;p.Children.Add(new Border{Background=new SolidColorBrush(Color.FromRgb(245,247,250)),CornerRadius=new CornerRadius(7),Padding=new Thickness(8),Margin=new Thickness(0,8,0,4),Child=metrics});
                var actions = new WrapPanel { Margin = new Thickness(0, 7, 0, 0) };
                int version=Convert.ToInt32(row["VersionNo"]);
                bool canIssue=user.Allows("Issue.Create");
                if(active&&typeActive&&canIssue)
                    actions.Children.Add(Ui.Button("استخدام",()=>IssuePage(studentId,id),true));
                else if(!active&&typeActive&&canManage)
                    actions.Children.Add(Ui.Button(canIssue?"تفعيل واستخدام":"تفعيل القالب",()=>PublishTemplate(id,version,canIssue,studentId),true));
                else if(!typeActive&&canManage)
                    actions.Children.Add(Ui.Button("تعديل نوع الوثيقة",()=>EditTemplate(row),true));
                if(canManage)actions.Children.Add(Ui.Button("فتح وربط",()=>MapFields(id)));
                if (!issueMode)
                {
                    var more = Ui.Button("خيارات", () => { });
                    more.Command = null;
                    var menu = new ContextMenu { FlowDirection = FlowDirection.RightToLeft };
                    void Item(string label, Action call)
                    {
                        var item = new MenuItem { Header = label };
                        item.Click += (_, _) => Ui.Run(call);
                        menu.Items.Add(item);
                    }
                    Item("تبديل المفضلة", () => { db.Exec("IF EXISTS(SELECT 1 FROM dbo.Favourites WHERE UserId=@u AND TemplateId=@i) DELETE dbo.Favourites WHERE UserId=@u AND TemplateId=@i ELSE INSERT dbo.Favourites VALUES(@u,@i)", ("@u", user.Id), ("@i", id)); TemplatesPage(); });
                    if (user.Admin)
                    {
                        Item("تاريخ الربط والاستعادة", () => BindingHistory(id));
                        Item("استنساخ القالب", () => CloneTemplate(id));
                        Item("حذف من المكتبة", () => { user.RequireAdmin(); if (Ui.Confirm("حذف القالب من المكتبة مع بقاء الأرشيف وإمكانية الاستعادة؟")) { db.Exec("UPDATE dbo.Templates SET Removed=1,Active=0,VersionNo=VersionNo+1 WHERE Id=@i", ("@i", id)); db.Audit(user.Id, "Remove template", id.ToString()); TemplatesPage(); } });
                    }
                    Item("فتح الملف الأصلي", () => { OpenWordCopy((byte[])db.Scalar("SELECT Content FROM dbo.Templates WHERE Id=@i", ("@i", id))!, "original"); db.Audit(user.Id, "Open original template", id.ToString()); });
                    Item("تنزيل الأصل", () => { SaveDoc((byte[])db.Scalar("SELECT Content FROM dbo.Templates WHERE Id=@i", ("@i", id))!, "Template_" + id); db.Audit(user.Id, "Export template", id.ToString()); });
                    Item("تنزيل النسخة المرتبطة", () => SaveDoc((byte[])db.Scalar("SELECT COALESCE(BoundContent,Content) FROM dbo.Templates WHERE Id=@i", ("@i", id))!, "Template_Bound_" + id));
                    if (user.Allows("Templates.Edit"))
                    {
                        Item("تعديل معلومات القالب", () => EditTemplate(row));
                        if(active)
                            Item("تعطيل القالب",()=>{if(!Ui.Confirm("تعطيل هذا القالب للإصدار الجديد؟ تبقى الوثائق المؤرشفة كما هي."))return;TemplatePublication.SetActive(db,user,id,version,false);TemplatesPage();});
                        else if(typeActive)
                            Item("اختبار الربط / تفعيل القالب",()=>PublishTemplate(id,version,false,null));
                        Item("ربط الموقعين", () => BindSigners(id));
                        Item("رفع نسخة جديدة", () => ImportTemplate(row));
                    }
                    more.ContextMenu = menu;
                    more.Click += (_, _) => { menu.PlacementTarget = more; menu.IsOpen = true; };
                    actions.Children.Add(more);
                }
                p.Children.Add(actions);
                var card = Ui.Card(p);
                card.Width = 316;
                card.MinHeight = 292;card.CornerRadius=new CornerRadius(16);card.Padding=new Thickness(16);
                card.ToolTip=Db.Str(row["OriginalName"]);
                var baseBorder=new SolidColorBrush(Color.FromRgb(225,230,237));
                card.MouseEnter+=(_,_)=>{card.BorderBrush=toneBrush;card.Effect=new DropShadowEffect{Color=tone,BlurRadius=18,Opacity=.14,ShadowDepth=3};};
                card.MouseLeave+=(_,_)=>{card.BorderBrush=baseBorder;card.Effect=null;};
                title.Cursor=System.Windows.Input.Cursors.Hand;
                title.MouseLeftButtonDown+=(_,e)=>{if(e.ClickCount==2)Ui.Run(()=>{if(active&&typeActive&&canIssue)IssuePage(studentId,id);else if(canManage)MapFields(id);});};
                card.Margin = new Thickness(6);
                card.BorderBrush = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(225, 225, 229));
                card.BorderThickness = new Thickness(1);
                cards.Children.Add(card);
            }
            counter.Text = count + " قالب";
            if (count == 0)
            {
                var empty = new StackPanel { Width = 340 };
                empty.Children.Add(Ui.Text("لا توجد قوالب مطابقة", 20, true));
                if (!issueMode && user.Allows("Templates.Edit"))
                    empty.Children.Add(Ui.Button("استيراد Word أو Excel", () => ImportTemplate(null), true));
                cards.Children.Add(Ui.Card(empty));
            }
        }
        search.TextChanged += (_, _) => Refresh();
        categories.SelectionChanged += (_, _) => Refresh();
        language.SelectionChanged += (_, _) => Refresh();
        scopeFilter.SelectionChanged+=(_,_)=>Refresh();format.SelectionChanged+=(_,_)=>Refresh();favourite.Checked+=(_,_)=>Refresh();favourite.Unchecked+=(_,_)=>Refresh();own.Checked+=(_,_)=>Refresh();own.Unchecked+=(_,_)=>Refresh();
        Refresh();
        SelectNav(issueMode?"إصدار وثيقة":"القوالب");
        Show(issueMode ? "اختيار قالب للإصدار" : "قوالب الوثائق", issueMode ? "اختر الوثيقة ثم ابحث عن الطالب" : "بحث  •  ربط الحقول بملف Word أو Excel  •  إصدار الوثيقة", root);
    }
    void PublishTemplate(int id,int version,bool openForIssue,int? studentId)
    {
        user.Require("Templates.Edit");
        if(!Ui.Confirm("تفعيل القالب الحالي وإتاحته للإصدار؟ لن يتغير ملف القالب أو ربط الحقول."))return;
        TemplatePublication.SetActive(db,user,id,version,true);
        if(openForIssue&&user.Allows("Issue.Create"))IssuePage(studentId,id);
        else{Ui.Info("تم تفعيل القالب. أصبح متاحاً للاستخدام.");TemplatesPage();}
    }
    static string LanguageLabel(string lang) => lang == "ar" ? "العربية" : lang == "en" ? "الإنجليزية" : "ثنائية اللغة";
    ComboBox ScopeChoices(object? selected=null)=>Choices(new[]{new Choice(null,"— حدد الفئة —"),new Choice("Students","الطلبة فقط"),new Choice("Graduates","الخريجون فقط"),new Choice("All","الطلبة والخريجون")},selected);
    void EditTemplate(DataRowView row)
    {
        user.Require("Templates.Edit");
        var w = Ui.Dialog("معلومات القالب", 600, 530);
        var p = new StackPanel();
        var name = Ui.Input(Db.Str(row["Name"]));
        var type = Choices(LookupChoices(db.Query("SELECT Id,NameAr Label FROM dbo.DocumentTypes WHERE Active=1"), optional: false), row["DocumentTypeId"]);
        var lang = Choices(new[] { new Choice("ar", "العربية"), new Choice("en", "الإنجليزية"), new Choice("bi", "ثنائي اللغة") }, row["Language"]);
        var active = new CheckBox { Content = "متاح للإصدار (تفعيل القالب)", IsChecked = Convert.ToBoolean(row["Active"]) };
        Ui.Label(p, "الاسم", name);
        Ui.Label(p, "النوع", type);
        Ui.Label(p, "اللغة", lang);
        var audience = Choices(new[] { new Choice("All", "للجنسين"), new Choice("Male", "مذكر"), new Choice("Female", "مؤنث") }, row["Audience"]);
        Ui.Label(p, "الجنس", audience);
        var personScope=ScopeChoices(row["PersonScope"]);Ui.Label(p,"الفئة المستهدفة",personScope);
        p.Children.Add(active);
        p.Children.Add(Ui.Text("التفعيل يراجع الربط المحفوظ. لا يلزم إعادة رفع الملف.",12));
        Ui.SetDialog(w,p,"حفظ",()=>{
            if(name.Text.Trim()==""||type.SelectedValue is not int typeId||personScope.SelectedValue==null)throw new ArgumentException("الاسم والنوع والفئة مطلوبة.");
            int id=Db.Id(row),version=Convert.ToInt32(row["VersionNo"]);
            using var c=db.Open();using var tx=c.BeginTransaction(IsolationLevel.Serializable);
            var current=TemplatePublication.ReadLocked(c,tx,id,version);
            using(var check=Db.Command(c,"SELECT COUNT(*) FROM dbo.DocumentTypes WITH(HOLDLOCK) WHERE Id=@i AND Active=1",tx,("@i",typeId)))
                if(Convert.ToInt32(check.ExecuteScalar())!=1)throw new InvalidOperationException("اختر نوع وثيقة نشطاً.");
            if(active.IsChecked==true)TemplatePublication.Validate((byte[])current["EffectiveContent"],TemplatePublication.ReadFields(c,tx,id),true);
            using var cmd=Db.Command(c,"UPDATE dbo.Templates SET Name=@n,DocumentTypeId=@t,Language=@l,Active=@a,Audience=@aud,PersonScope=@scope,VersionNo=VersionNo+1 WHERE Id=@i AND VersionNo=@v AND Removed=0",tx,("@n",name.Text.Trim()),("@t",typeId),("@l",lang.SelectedValue),("@a",active.IsChecked==true),("@aud",audience.SelectedValue),("@scope",personScope.SelectedValue),("@i",id),("@v",version));
            if(cmd.ExecuteNonQuery()!=1)throw new InvalidOperationException("تغير القالب. حدّث القائمة.");
            Db.Audit(c,tx,user.Id,"Update template",name.Text.Trim());tx.Commit();
        });
        if (w.ShowDialog() == true)
            TemplatesPage();
    }
    void ImportTemplate(DataRowView? previous)
    {
        user.Require("Templates.Edit");
        var open = new OpenFileDialog { Filter = "قوالب Office (*.docx;*.xlsx)|*.docx;*.xlsx|Word (*.docx)|*.docx|Excel (*.xlsx)|*.xlsx", InitialDirectory = Path.Combine(AppContext.BaseDirectory, "Templates") };
        if (open.ShowDialog() != true)
            return;
        if (new FileInfo(open.FileName).Length > 20 * 1024 * 1024)
            throw new ArgumentException("القالب يجب أن يكون أقل من 20 MB.");
        var bytes = File.ReadAllBytes(open.FileName);
        bool excel=ExcelTemplateEngine.IsExcel(bytes);if(excel)ExcelTemplateEngine.CheckPackage(bytes);
        var tokens = Documents.Detect(bytes);
        var labels = Documents.BindingLabels(bytes);
        var w = Ui.Dialog("استيراد قالب جديد", 690, 650);
        var p = new StackPanel();
        var name = Ui.Input(previous == null ? Path.GetFileNameWithoutExtension(open.FileName) : Db.Str(previous["Name"]));
        var type = Choices(LookupChoices(db.Query("SELECT Id,NameAr Label FROM dbo.DocumentTypes WHERE Active=1"), optional: false), previous?["DocumentTypeId"]);
        bool hasAr = tokens.Any(t => t.EndsWith("_AR", StringComparison.OrdinalIgnoreCase)), hasEn = tokens.Any(t => t.EndsWith("_EN", StringComparison.OrdinalIgnoreCase));
        string guess = hasAr && hasEn ? "bi" : hasEn ? "en" : hasAr ? "ar" : excel ? "ar" : System.Text.RegularExpressions.Regex.IsMatch(string.Join(" ", Documents.ReadParagraphs(bytes).Select(x => x.Text)), @"[؀-ۿ]") ? "ar" : "en";
        var lang = Choices(new[] { new Choice("ar", "العربية"), new Choice("en", "الإنجليزية"), new Choice("bi", "ثنائي اللغة") }, previous?["Language"] ?? guess);
        if (previous == null)
        {
            string fileKey = Path.GetFileNameWithoutExtension(open.FileName).ToLowerInvariant();
            string code = excel || fileKey.Contains("transcript") || fileKey.Contains("درجات") ? "Transcript" : fileKey.Contains("rank") || fileKey.Contains("تسلسل") ? "RankCertificate" : fileKey.Contains("certificate") || fileKey.Contains("تخرج") ? "Certificate" : "Other";
            var suggested = db.Scalar("SELECT Id FROM dbo.DocumentTypes WHERE Active=1 AND Code=@c", ("@c", code));
            if (suggested is int)
                type.SelectedValue = suggested;
        }
        var personScope=ScopeChoices(previous?["PersonScope"]);
        var disable = new CheckBox { Content = "تعطيل النسخة السابقة فقط عند حفظ وتفعيل الجديدة", IsChecked = false };
        var audience = Choices(new[]{new Choice("All","للجنسين"),new Choice("Male","مذكر"),new Choice("Female","مؤنث")}, previous?["Audience"]??"All");
        Ui.Label(p, "اسم القالب", name);
        Ui.Label(p, "نوع الوثيقة", type);
        Ui.Label(p, "اللغة", lang);
        Ui.Label(p, "الجنس", audience);
        Ui.Label(p,"الفئة المستهدفة (إجباري)",personScope);
        if (previous != null)
            p.Children.Add(disable);
        p.Children.Add(Ui.Text("الحقول المرتبطة داخل الملف: " + tokens.Length, 18, true));
        p.Children.Add(Ui.Text(tokens.Length == 0 ? excel?"حدد الخلايا والنطاقات داخل Excel واربطها بعد الاستيراد.":"حدّد النصوص داخل Word واربطها بعد الاستيراد." : "يمكن مراجعة الحقول ومصادر بياناتها في لوحة الربط."));
        p.Children.Add(Ui.Text("تأكد من أن الملف صادر من مصدر موثوق. تُحفظ كل نسخة في قاعدة البيانات."));
        var library = DynamicVariables.Library(db).ToDictionary(x => x.Token, StringComparer.OrdinalIgnoreCase);
        var last = previous == null ? new Dictionary<string, Definition>(StringComparer.OrdinalIgnoreCase) : DynamicVariables.Load(db, Db.Id(previous)).ToDictionary(x => x.Token, StringComparer.OrdinalIgnoreCase);
        int id = 0;
        Ui.SetDialog(w, p, "استيراد القالب", () =>
        {
            if (name.Text.Trim() == "" || type.SelectedValue == null || personScope.SelectedValue==null)
                throw new ArgumentException("الاسم والنوع والفئة مطلوبة.");
            using var c = db.Open();
            using var tx = c.BeginTransaction();
            using var insert = Db.Command(c, "INSERT dbo.Templates(Name,Language,OriginalName,Content,DocumentTypeId,VersionNo,Audience,PersonScope,Active) OUTPUT INSERTED.Id VALUES(@n,@l,@f,@b,@ty,@v,@aud,@scope,0)", tx, ("@n", name.Text.Trim()), ("@l", lang.SelectedValue), ("@f", Path.GetFileName(open.FileName)), ("@b", bytes), ("@ty", type.SelectedValue), ("@v", previous == null ? 1 : Convert.ToInt32(previous["VersionNo"]) + 1),("@aud",audience.SelectedValue),("@scope",personScope.SelectedValue));
            id = Convert.ToInt32(insert.ExecuteScalar());
            int sort = 0;
            foreach (var token in tokens.Where(x => !Documents.CourseToken(x)))
            {
                Definition d = last.TryGetValue(token, out var prev) ? prev with
                {
                    Id = 0,
                    Token = token
                } : library.TryGetValue(token, out var match) ? match with
                {
                    Id = 0,
                    VariableId = match.Id,
                    Token = token,
                    SortOrder = sort
                } : Definition.New(token, sort) with
                {
                    Label = labels.GetValueOrDefault(token) ?? Definition.New(token, sort).Label
                };
                DynamicVariables.InsertMapping(c, tx, id, d);
                sort++;
            }
            if (previous != null)
            {
                using var copy = Db.Command(c, "INSERT dbo.TemplateSignatories(TemplateId,Slot,SignatoryId,PositionId) SELECT @new,Slot,SignatoryId,PositionId FROM dbo.TemplateSignatories WHERE TemplateId=@old", tx, ("@new", id), ("@old", Db.Id(previous)));
                copy.ExecuteNonQuery();

            }
            Db.Audit(c, tx, user.Id, "Import template", name.Text.Trim());
            tx.Commit();
        });
        if (w.ShowDialog() == true)
            MapFields(id,previous!=null&&disable.IsChecked==true?Db.Id(previous):null,previous!=null&&disable.IsChecked==true?Convert.ToInt32(previous["VersionNo"]):null);
    }
    void BindSigners(int id)
    {
        user.Require("Templates.Edit");
        var w = Ui.Dialog("ربط المخولين بالقالب", 720, 700);
        var p = new StackPanel();
        p.Children.Add(Ui.Text("حدد موقعاً ثابتاً أو منصباً لكل خانة. المنصب يختار المكلف النشط في تاريخ إصدار الوثيقة تلقائياً."));
        var fixedChoices = LookupChoices(db.Query("SELECT Id,NameAr Label FROM dbo.Signatories WHERE Active=1 ORDER BY NameAr"));
        var positions = LookupChoices(db.Query(Catalogs.RefLookup("Positions")));
        var old = db.Query("SELECT * FROM dbo.TemplateSignatories WHERE TemplateId=@i", ("@i", id));
        var slots = new List<(ComboBox Person, ComboBox Position)>();
        for (int i = 1; i <= 3; i++)
        {
            var existing = old.Rows.Cast<DataRow>().FirstOrDefault(r => (int)r["Slot"] == i);
            var signer = Choices(fixedChoices, existing?["SignatoryId"] as int?);
            var pos = Choices(positions, existing?["PositionId"] as int?);
            var card = new StackPanel();
            card.Children.Add(Ui.Text("الموقع " + i, 19, true));
            Ui.Label(card, "شخص محدد (اختياري)", signer);
            Ui.Label(card, "أو منصب إداري (اختياري)", pos);
            slots.Add((signer, pos));
            p.Children.Add(Ui.Card(card));
        }
        Ui.SetDialog(w, p, "حفظ الارتباط", () => { using var c = db.Open(); using var tx = c.BeginTransaction(); using (var del = Db.Command(c, "DELETE dbo.TemplateSignatories WHERE TemplateId=@i", tx, ("@i", id))) del.ExecuteNonQuery(); int i = 0; foreach (var slot in slots) { i++; var person = slot.Person.SelectedValue as int?; var position = slot.Position.SelectedValue as int?; if (person != null && position != null) throw new ArgumentException("اختر شخصاً أو منصباً فقط في كل خانة."); if (person == null && position == null) continue; using var ins = Db.Command(c, "INSERT dbo.TemplateSignatories(TemplateId,Slot,SignatoryId,PositionId) VALUES(@i,@s,@p,@pos)", tx, ("@i", id), ("@s", i), ("@p", person), ("@pos", position)); ins.ExecuteNonQuery(); } using (var rev = Db.Command(c, "UPDATE dbo.Templates SET VersionNo=VersionNo+1 WHERE Id=@i", tx, ("@i", id))) rev.ExecuteNonQuery(); Db.Audit(c, tx, user.Id, "Bind signatories", id.ToString()); tx.Commit(); });
        w.ShowDialog();
    }
    ComboBox TemplateSelector(int? typeId = null, int? selected = null)
    {
        var items = db.Query("SELECT t.Id,t.Name+N' • '+t.Language+N' • v'+CONVERT(nvarchar(12),VersionNo) Label FROM dbo.Templates t LEFT JOIN dbo.DocumentTypes d ON d.Id=t.DocumentTypeId WHERE t.Active=1 AND t.Removed=0 AND(d.Active=1 OR d.Id IS NULL) AND(@ty IS NULL OR t.DocumentTypeId=@ty) ORDER BY t.Name", ("@ty", typeId));
        if(selected is int wanted&&!items.AsEnumerable().Any(r=>Convert.ToInt32(r["Id"])==wanted))
            throw new InvalidOperationException("القالب المحدد ليس متاحاً للإصدار. فعّله من القوالب أو اختر نوعاً نشطاً ثم حاول مجدداً. لم يتم اختيار قالب آخر مكانه.");
        return Choices(LookupChoices(items, optional: false), selected);
    }
    void IssuePage() => TemplateGallery(true, null);
    void IssuePage(int? initialStudent) => TemplateGallery(true, initialStudent);
    sealed record ResumeRequest(int Id,int Owner,string State,byte[] Revision,IssueDraft Draft,bool ReadOnly=false,Action? Preview=null,Action? Return=null);
    void IssuePage(int? initialStudent, int? initialTemplate, ResumeRequest? resume=null)
    {
        bool viewOnly=resume?.ReadOnly==true;
        if(viewOnly){RequireRequests();if(!RequestWorkflow.CanSee(user,resume!.Owner))throw new InvalidOperationException("غير مخول.");}else user.Require("Issue.Create");
        var saved=resume==null?null:viewOnly?resume.Draft:IssueService.Unsigned(resume.Draft);
        if(resume!=null)SelectNav("معاملات الوثائق");else SelectNav("إصدار وثيقة");
        if(resume!=null && !viewOnly && !RequestWorkflow.CanEdit(user,resume.Owner,resume.State))throw new InvalidOperationException("لا يمكن تعديل هذه المعاملة.");
        string Scope(int? tid)=>tid==null?"All":Db.Str(db.Scalar("SELECT PersonScope FROM dbo.Templates WHERE Id=@i",("@i",tid)));
        List<Choice> SearchStudents(string query, int? keep, string scope)
        {
            var data = db.Query("SELECT TOP(60) Id,NameAr,NameEn,StudentNo,CASE WHEN EXISTS(SELECT 1 FROM dbo.Graduates g WHERE g.StudentId=s.Id) THEN N'خريج' ELSE N'طالب' END PersonType FROM dbo.Students s WHERE Active=1 AND (@scope='All' OR (@scope='Students' AND NOT EXISTS(SELECT 1 FROM dbo.Graduates g WHERE g.StudentId=s.Id)) OR (@scope='Graduates' AND EXISTS(SELECT 1 FROM dbo.Graduates g WHERE g.StudentId=s.Id))) AND (Id=@keep OR (@q<>N'' AND (CHARINDEX(@q,NameAr)>0 OR CHARINDEX(@q,NameEn)>0 OR CHARINDEX(@q,StudentNo)>0))) ORDER BY CASE WHEN Id=@keep THEN 0 ELSE 1 END,NameAr", ("@keep", keep), ("@q", query),("@scope",scope));
            var results = new List<Choice> { new(null, "إدخال يدوي دون سجل طالب") };
            results.AddRange(data.Rows.Cast<DataRow>().Select(r => new Choice(r["Id"], Db.Str(r["PersonType"]) + " • " + Db.Str(r["NameAr"]) + " • " + Db.Str(r["StudentNo"]) + " • " + Db.Str(r["NameEn"]))));
            return results;
        }
        var choices = saved==null?SearchStudents("", initialStudent,Scope(initialTemplate)):new List<Choice>{new(saved.StudentId,saved.StudentName+" • سجل محفوظ")};
        if(saved?.StudentId is int oldSid && choices.All(c=>!Equals(c.Value,oldSid)))choices.Add(new(oldSid,saved.StudentName+" • سجل محفوظ"));
        var outer = new DockPanel();
        var actions = new WrapPanel();
        DockPanel.SetDock(actions, Dock.Bottom);
        outer.Children.Add(actions);
        var content = new Grid();
        content.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(330) });
        content.ColumnDefinitions.Add(new ColumnDefinition());
        var selectors = new StackPanel();
        selectors.Children.Add(Ui.Text("اختيار الوثيقة والطالب", 19, true));
        var type = saved==null?Choices(LookupChoices(db.Query("SELECT Id,NameAr Label FROM dbo.DocumentTypes WHERE Active=1 ORDER BY NameAr")), null):Choices(new[]{new Choice(saved.Template.TypeId,saved.Template.TypeName)},saved.Template.TypeId);
        selectors.Children.Add(Ui.Button(resume==null?"العودة لاختيار بطاقة القالب":"رجوع إلى معاملات الوثائق", () => {if(resume==null)TemplateGallery(true,initialStudent);else if(viewOnly||Ui.Confirm("العودة بدون حفظ التغييرات؟")){if(resume.Return!=null)resume.Return();else RequestsPage();}}));
        if(resume!=null)selectors.Children.Add(Ui.Text((viewOnly?"عرض المعاملة #":"استكمال المعاملة #")+resume.Id,18,true));
        Ui.Label(selectors, "تغيير نوع الوثيقة (اختياري)", type);
        var templates = saved==null?TemplateSelector(selected: initialTemplate):Choices(new[]{new Choice(saved.Template.Id,saved.Template.Name+" • v"+saved.Template.Version)},saved.Template.Id);
        if(saved!=null) {templates.IsEnabled=false;type.IsEnabled=false;}
        Ui.Label(selectors, "القالب", templates);
        var search = Ui.Input();
        Ui.Label(selectors, "اكتب الاسم أو الرقم الجامعي", search);
        var student = Choices(choices, initialStudent);
        Button? addStudent=null;
        var scopeLabel=Ui.Text("",13,true);selectors.Children.Add(scopeLabel);
        Ui.Label(selectors, "الطالب / الخريج", student);
        if(saved!=null){student.IsEnabled=false;search.IsEnabled=false;}
        var manualPanel = new StackPanel();
        var manual = Ui.Input(saved?.StudentId==null?saved?.StudentName??"":"");
        Ui.Label(manualPanel, "اسم صاحب الوثيقة (وضع الإدخال اليدوي)", manual);
        var manualEn = Ui.Input(saved?.ManualNameEn??"", true);
        Ui.Label(manualPanel, "الاسم الإنجليزي (اختياري)", manualEn);
        var gender = Choices(new[] { new Choice(null, "غير محدد"), new Choice("Male", "ذكر"), new Choice("Female", "أنثى") },saved?.ManualGender);
        Ui.Label(manualPanel, "الجنس للإدخال اليدوي", gender);
        selectors.Children.Add(manualPanel);
        var date = new DatePicker { SelectedDate = saved?.Date??DateTime.Today };
        Ui.Label(selectors, "تاريخ الإصدار", date);
        var no = Ui.Input(saved?.ManualNumber??"", true);
        Ui.Label(selectors, "عدد يدوي (فارغ = تلقائي)", no);
        selectors.Children.Add(Ui.Text("تظهر قائمة اختيار المخولين داخل حقول المسؤول المرتبطة بالقالب.",12));
        int?[] selectedSigners=saved?.SignerIds is {Length:3} ids?(int?[])ids.Clone():new int?[3];
        SignerSelection? signerSelection=null;
        var mode=Choices(new[]{new Choice("mixed","مختلط — تعبئة واستكمال"),new Choice("auto","تلقائي — من البيانات"),new Choice("manual","يدوي — إدخال الحقول")}, saved?.FillMode??"mixed");
        if(saved!=null)mode.IsEnabled=false;
        Ui.Label(selectors,"طريقة التعبئة",mode);
        var info = new StackPanel();
        info.Children.Add(Ui.Text("حقول الوثيقة", 23, true));
        var formStatus = Ui.Text("", 13, true);
        info.Children.Add(formStatus);
        var formHost = new ContentControl();
        info.Children.Add(formHost);
        var left = Ui.Card(new ScrollViewer { Content = selectors, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        left.Margin = new Thickness(0, 0, 10, 0);
        var right = Ui.Card(new ScrollViewer { Content = info, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        Grid.SetColumn(right, 1);
        content.Children.Add(left);
        content.Children.Add(right);
        outer.Children.Add(content);
        content.RowDefinitions.Add(new RowDefinition());content.RowDefinitions.Add(new RowDefinition{Height=new GridLength(0)});
        content.SizeChanged+=(_,_)=>{
            bool compact=content.ActualWidth>0&&content.ActualWidth<780;
            content.ColumnDefinitions[0].Width=compact?new GridLength(1,GridUnitType.Star):new GridLength(330);
            content.ColumnDefinitions[1].Width=compact?new GridLength(0):new GridLength(1,GridUnitType.Star);
            content.RowDefinitions[0].Height=new GridLength(1,GridUnitType.Star);
            content.RowDefinitions[1].Height=compact?new GridLength(1.35,GridUnitType.Star):new GridLength(0);
            Grid.SetColumn(right,compact?0:1);Grid.SetRow(right,compact?1:0);
            left.Margin=compact?new Thickness(0,0,0,8):new Thickness(0,0,10,0);
        };
        bool updating = false;
        TemplateInfo? template = null;
        List<Definition>? defs = null;
        IssueForm? form = null;
        string? currentContext = null;
        string? lastPreview = null;
        List<Dictionary<string,string>>? savedCourses=saved?.Courses;
        int? Sid() => student.SelectedValue as int?;
        DateTime Date() => date.SelectedDate?.Date ?? throw new ArgumentException("اختر التاريخ.");
        int?[] SignerIds() => signerSelection?.Ids ?? selectedSigners;
        string Context() => string.Join("|", templates.SelectedValue, Sid(), Date().ToString("yyyy-MM-dd"), manual.Text.Trim(), manualEn.Text.Trim(), gender.SelectedValue, mode.SelectedValue);
        void Defaults()
        {
            if (templates.SelectedValue is int tid)
            {
                selectedSigners=IssueService.DefaultSigners(db,tid,Date());
                signerSelection=null;
            }
        }
        void Fill()
        {
            manualPanel.Visibility = Sid() == null ? Visibility.Visible : Visibility.Collapsed;
            if (templates.SelectedValue is not int tid)
            {
                form = null;
                template = null;
                formHost.Content = Ui.Text("لا توجد قوالب نشطة. استورد قالباً أولاً.");
                return;
            }
            template = saved?.Template??TemplateInfo.Get(db, tid);
            defs = saved?.Fields??DynamicVariables.Load(db, tid);
            scopeLabel.Text=DocumentPolicy.ScopeLabel(template.PersonScope);
            if(viewOnly){form=new IssueForm(db,defs,new(),new(saved!.Images,StringComparer.OrdinalIgnoreCase),saved.Values,readOnly:true);formHost.Content=form.View;formStatus.Text="البيانات المحفوظة مع المعاملة • عرض فقط";return;}
            if(addStudent!=null)addStudent.Visibility=template.PersonScope=="Graduates"?Visibility.Collapsed:Visibility.Visible;
            if (Documents.HasObsoleteMarkers(template.Content) || Documents.Detect(template.Content).Length == 0)
            {
                form = null;
                formHost.Content = Ui.Text("يحتاج هذا القالب إلى الربط المباشر أولاً. افتح القوالب واربط المواضع واحفظها.", 18, true);
                return;
            }
            selectedSigners=(int?[])SignerIds().Clone();
            signerSelection=new SignerSelection(db,Date,selectedSigners);
            signerSelection.Changed+=(_,_)=>lastPreview=null;
            var source = saved==null?IssueService.Sources(db, Sid(), SignerIds(), Date(), manual.Text.Trim(), Db.Str(gender.SelectedValue), template.TypeId):new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
            if (Sid() == null && manualEn.Text.Trim() != "")
                source["student.NameEn"] = manualEn.Text.Trim();
            source["system.DocumentNo"] = no.Text.Trim();
            bool isManual=Db.Str(mode.SelectedValue)=="manual", isAuto=Db.Str(mode.SelectedValue)=="auto";
            var images=saved==null?IssueService.Images(db,isManual?defs.Where(d=>SignerDirectory.Slot(d.SourceKey)>=0):defs,SignerIds(),Sid()):new Dictionary<string,byte[]>(saved.Images,StringComparer.OrdinalIgnoreCase);
            if(isManual)source=source.Where(x=>x.Key.StartsWith("system.")||SignerDirectory.Slot(x.Key)>=0).ToDictionary(x=>x.Key,x=>x.Value);
            form = new IssueForm(db, defs, source, images, saved?.Values, autoOnly:saved==null&&isAuto,signerSelection:signerSelection);
            formHost.Content = form.View;
            formStatus.Text = saved!=null?"هذه القيم حُفظت في المسودة. أكملها دون إعادة استدعاء البيانات الأصلية.":isManual ? "وضع يدوي: أدخل القيم مباشرة." : isAuto ? "وضع تلقائي: القيم من المصادر المحددة. يمكن إكمال الأمر الجامعي الناقص هنا؛ اختر مختلط لباقي النواقص." : Sid() == null ? "إدخال يدوي — أكمل الحقول المطلوبة." : "تم استدعاء بيانات الطالب من قاعدة البيانات؛ أكمل أي قيمة ناقصة.";
            currentContext = Context();
            lastPreview = null;
        }
        void ReloadDefaults()
        {
            if (updating)
                return;
            updating = true;
            try
            {
                if(saved==null){
                    var keep=Sid();
                    student.ItemsSource=SearchStudents(search.Text.Trim(),keep,Scope(templates.SelectedValue as int?));
                    student.SelectedValue=keep;if(student.SelectedIndex<0)student.SelectedIndex=0;
                    Defaults();
                }
                Fill();
            }
            finally { updating = false; }
        }
        type.SelectionChanged += (_, _) => Ui.Run(() => { if (updating) return; updating = true; try { var keep=Sid();var next = TemplateSelector(type.SelectedValue as int?); templates.ItemsSource = next.ItemsSource; templates.SelectedIndex = 0; student.ItemsSource=SearchStudents(search.Text.Trim(),keep,Scope(templates.SelectedValue as int?));student.SelectedValue=keep;if(student.SelectedIndex<0)student.SelectedIndex=0; Defaults(); Fill(); } finally { updating = false; } });
        templates.SelectionChanged += (_, _) => Ui.Run(ReloadDefaults);
        date.SelectedDateChanged += (_, _) => {if(saved==null)Ui.Run(ReloadDefaults);else currentContext=Context();lastPreview=null;};
        student.SelectionChanged += (_, _) => { if (!updating) Ui.Run(Fill); };
        mode.SelectionChanged += (_,_)=> {if(!updating) Ui.Run(Fill);};
        var timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(350) };
        timer.Tick += (_, _) => { timer.Stop(); Ui.Run(() => { var selected = Sid(); var results = SearchStudents(search.Text.Trim(), selected, Scope(templates.SelectedValue as int?)); updating = true; try { student.ItemsSource = results; student.SelectedValue = selected; if (student.SelectedIndex < 0) student.SelectedIndex = 0; } finally { updating = false; } if (search.IsKeyboardFocusWithin && search.Text.Trim() != "" && results.Count > 1) student.IsDropDownOpen = true; }); };
        search.TextChanged += (_, _) => { timer.Stop(); timer.Start(); };
        search.Unloaded += (_, _) => timer.Stop();
        if (saved==null && user.Allows("Students.Edit"))
        {
            var studentButtons = new WrapPanel();
            studentButtons.Children.Add(Ui.Button("تعديل سجل الطالب", () =>
            {
                if (Sid() is not int sid)
                    throw new ArgumentException("اختر الطالب أولاً.");
                var record = db.Query(Catalogs.Students.Query.Replace(" ORDER BY s.NameAr", " AND s.Id=@id"), ("@id", sid));
                if (record.Rows.Count != 1)
                {
                    if(user.Allows("Graduates.Approve") && Convert.ToInt32(db.Scalar("SELECT COUNT(*) FROM dbo.Graduates WHERE StudentId=@i",("@i",sid)))==1){ EditGraduate(sid); return; }
                    throw new InvalidOperationException("السجل غير متاح.");
                }
                var current = record.Rows[0];
                var values = Forms.Edit(db, Catalogs.Students, Db.ToMap(current));
                if (values == null)
                    return;
                if (current["RowVersion"] is byte[] rv)
                    values["OriginalRowVersion"] = rv;
                Forms.Save(db, user, Catalogs.Students, values, sid);
                updating = true;
                try
                {
                    student.ItemsSource = SearchStudents(search.Text.Trim(), sid,Scope(templates.SelectedValue as int?));
                    student.SelectedValue = sid;
                }
                finally { updating = false; }
                Fill();
            }));
            addStudent=Ui.Button("+ طالب جديد", () =>
            {
                var values = Forms.Edit(db, Catalogs.Students, null);
                if (values == null)
                    return;
                Forms.Save(db, user, Catalogs.Students, values, null);
                search.Text = Db.Str(values.GetValueOrDefault("StudentNo"));
                if (search.Text == "")
                    search.Text = Db.Str(values.GetValueOrDefault("NameAr"));
                Ui.Info("تم حفظ الطالب؛ اختر سجله من نتائج البحث.");
            });studentButtons.Children.Add(addStudent);
            selectors.Children.Add(studentButtons);
        }
        if(saved==null)selectors.Children.Add(Ui.Button("تعبئة / إعادة تعبئة الحقول", () => { if (Ui.Confirm("تعبئة الحقول من المصادر الحالية؟ تُستبدل التعديلات اليدوية السابقة.")) Fill(); }, true));
        selectors.Children.Add(Ui.Text("اختيار طالب يعبّئ الحقول مباشرة. يمكن اختيار المسؤول مباشرةً من الحقل دون إعادة تعبئة بيانات الطالب.", 11));
        var recipient = Ui.Input(saved?.Recipient??"");
        Ui.Label(selectors, "الجهة المستفيدة", recipient);
        if(viewOnly)
        {
            date.IsEnabled=false;no.IsReadOnly=true;manual.IsReadOnly=true;manualEn.IsReadOnly=true;gender.IsEnabled=false;recipient.IsReadOnly=true;
            if(resume!.Preview!=null && (resume.State!="Issued"||user.Allows("Archive.View")))actions.Children.Add(Ui.Button("معاينة الوثيقة",resume.Preview,true));
            actions.Children.Add(Ui.Button("الدرجات المحفوظة",()=>SavedCoursesDialog(saved!.Courses)));
            actions.Children.Add(Ui.Button("العودة للمعاملات",resume.Return??RequestsPage));
            Fill();Show("عرض المعاملة #"+resume.Id,"إصدار القالب "+saved!.Template.Version+" • "+WorkflowPolicy.Label(resume.State)+" • للقراءة فقط",outer);return;
        }
        IssueDraft Draft(bool validateSigners=false)
        {
            if (template == null || defs == null || form == null)
                throw new InvalidOperationException("لا يوجد قالب.");
            if (saved==null && currentContext != Context())
                throw new InvalidOperationException("تغير الطالب أو الموقع أو التاريخ؛ اضغط إعادة التعبئة.");
            if(validateSigners)signerSelection?.Validate();
            var draft=saved==null?IssueService.Draft(db, template, Sid(), manual.Text.Trim() != "" ? manual.Text.Trim() : manualEn.Text.Trim(), Date(), no.Text, defs, form.Read(), form.Images)
                : saved with {Template=template,Fields=defs,Values=form.Read(),Images=form.Images,Date=Date(),ManualNumber=no.Text.Trim(),StudentName=saved.StudentId==null?manual.Text.Trim():saved.StudentName,Courses=savedCourses??saved.Courses};
            if(string.IsNullOrWhiteSpace(draft.StudentName))throw new ArgumentException("اسم صاحب الوثيقة مطلوب.");
            return IssueService.Unsigned(draft with
            {
                Recipient = recipient.Text.Trim(), SignerIds=(int?[])SignerIds().Clone(),FillMode=Db.Str(mode.SelectedValue),ManualNameEn=manualEn.Text.Trim(),ManualGender=Db.Str(gender.SelectedValue)
            });
        }
        if(resume!=null)selectors.Children.Add(Ui.Button("تحديث القالب إلى الإصدار الحالي",()=>{
            var old=Draft();var latest=TemplateInfo.Get(db,old.Template.Id);
            if(latest.Version==old.Template.Version){Ui.Info("هذه المسودة تستخدم الإصدار الحالي بالفعل.");return;}
            if(old.StudentId is int id && !DocumentPolicy.AllowsPerson(latest.PersonScope,Convert.ToInt32(db.Scalar("SELECT COUNT(*) FROM dbo.Graduates WHERE StudentId=@i",("@i",id)))>0))
                throw new ArgumentException("الإصدار الحالي من القالب لا يناسب فئة هذا السجل.");
            if(!Ui.Confirm("الانتقال من الإصدار "+old.Template.Version+" إلى "+latest.Version+"؟ ستبقى قيم الحقول المطابقة، وتُعبّأ الحقول الجديدة من مصادرها. احفظ المسودة بعد المراجعة."))return;
            var newDefs=DynamicVariables.Load(db,latest.Id);
            var src=IssueService.Sources(db,old.StudentId,SignerIds(),Date(),manual.Text.Trim(),Db.Str(gender.SelectedValue),latest.TypeId);
            if(old.StudentId==null)src["student.NameEn"]=manualEn.Text.Trim();
            if(Db.Str(mode.SelectedValue)=="manual")src=src.Where(x=>x.Key.StartsWith("system.")||SignerDirectory.Slot(x.Key)>=0).ToDictionary(x=>x.Key,x=>x.Value);
            var vals=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);var images=new Dictionary<string,byte[]>(StringComparer.OrdinalIgnoreCase);
            foreach(var f in newDefs){
                bool same=old.Fields.Any(x=>x.Token.Equals(f.Token,StringComparison.OrdinalIgnoreCase)&&x.DataType==f.DataType&&x.SourceKey==f.SourceKey);
                vals[f.Token]=same&&old.Values.TryGetValue(f.Token,out var v)?v:DynamicVariables.Initial(db,f,src);
                if(same&&old.Images.TryGetValue(f.Token,out var b))images[f.Token]=b;
            }
            saved=IssueService.Unsigned(old with{Template=latest,Fields=newDefs,Values=vals,Images=images});
            updating=true;try{templates.ItemsSource=new[]{new Choice(latest.Id,latest.Name+" • v"+latest.Version)};templates.SelectedValue=latest.Id;Fill();}finally{updating=false;}
        }));
        selectors.Children.Add(Ui.Button("درجات الطالب والمواد", () => { if (Sid() is not int id) throw new ArgumentException("اختر السجل أولاً."); GradeWorkspace(id,()=>{if(saved!=null&&Ui.Confirm("استدعاء الدرجات الحالية إلى هذه المسودة؟"))savedCourses=Documents.Courses(db,id);lastPreview=null;}); }));
        actions.Children.Add(Ui.Button("طباعة بلا درجات", () =>
        {
            user.Require("Archive.Print");
            var draft = Draft();
            if (!Documents.Detect(draft.Template.Content).Any(Documents.CourseToken))
                throw new ArgumentException("اختر قالباً فيه جدول درجات.");
            if (draft.Courses.Count == 0 && draft.StudentId is int sid)
                draft = draft with
                {
                    Courses = Documents.Plan(db, sid)
                };
            if (draft.Courses.Count == 0)
                throw new ArgumentException("أدخل مواد القسم أولاً.");
            draft=draft with {Courses=draft.Courses.Select(row=>new Dictionary<string,string>(row,StringComparer.OrdinalIgnoreCase)).ToList()};
            foreach (var row in draft.Courses)
                foreach (var key in new[] { "COURSE_SCORE", "COURSE_GRADE_AR", "COURSE_GRADE_EN" })
                    row[key] = "";
            var bytes = IssueService.DraftPreview(draft);
            if (Ui.Confirm("طباعة نسخة قبل الأرشفة بدون درجات؟ لا يخصص هذا الإجراء عدداً رسمياً."))
            {
                WithTempDoc(bytes, Documents.WordPrint);
                db.Audit(user.Id, "Print ungraded preview", draft.StudentName);
            }
        }));
        actions.Children.Add(Ui.Button("حساب وتحقق", () => { var draft = Draft(true); var vals = IssueService.FinalValues(draft, draft.ManualNumber == "" ? "PREVIEW" : draft.ManualNumber, true); foreach(var field in draft.Fields.Where(f=>f.SourceKey=="system.DocumentNo"&&draft.ManualNumber==""))vals[field.Token]=""; form!.ShowResults(vals); Ui.Info("الحقول المطلوبة مكتملة."); }));
        actions.Children.Add(Ui.Button("معاينة الوثيقة", () => { var draft = Draft(); var bytes=IssueService.DraftPreview(draft); DocumentPreviewWindow(bytes,"HucDoc_preview",draft.StudentName,"معاينة قبل الإصدار"); try{var d=Draft(true);lastPreview=IssueService.Fingerprint(d);}catch{lastPreview=null;} }));
        int SaveRequest()
        {
            var d=Draft();
            if(resume==null)return RequestWorkflow.Save(db,user,d);
            RequestWorkflow.Change(db,user,resume.Id,resume.Owner,resume.State,resume.Revision,"Preparing",null,d);return resume.Id;
        }
        actions.Children.Add(Ui.Button("حفظ ومتابعة",()=>{var id=SaveRequest();OpenRequestForm(id);},true));
        actions.Children.Add(Ui.Button("حفظ والرجوع",()=>{var id=SaveRequest();RequestsWorkspace(id);}));
        actions.Children.Add(Ui.Button("إرسال للتدقيق",()=>{var d=Draft(true);IssueService.Preview(d,true);if(!Ui.Confirm("إرسال المعاملة للتدقيق؟"))return;if(resume!=null){RequestWorkflow.Change(db,user,resume.Id,resume.Owner,resume.State,resume.Revision,"Review",null,d);RequestsWorkspace(resume.Id);}else{var id=RequestWorkflow.Save(db,user,d);var row=RequestRow(id);RequestWorkflow.Change(db,user,id,user.Id,"Draft",(byte[])row["Revision"],"Review",null,d);RequestsWorkspace(id);}},true));
        var issueButton=Ui.Button("إصدار وأرشفة", () => { user.Require("Issue.Create"); var draft = Draft(true); var fingerprint = IssueService.Fingerprint(draft); if (lastPreview == null || lastPreview != fingerprint) { if (!Ui.Confirm("تم التحقق من الحقول. لم تتطابق المعاينة مع القيم الحالية أو لم تُفتح بعد. متابعة الإصدار؟")) return; } else if (!Ui.Confirm("تأكيد إصدار الوثيقة؟")) return; int requestId=resume?.Id??RequestWorkflow.Save(db,user,draft);
            try{var revision=resume?.Revision??(byte[])RequestRow(requestId)["Revision"];var result=IssueService.Issue(db,user,new[]{draft},requestId,revision,true).Single();Ui.Info("تم الإصدار: "+result.Number);RequestsWorkspace(requestId);}
            catch{RequestsWorkspace(requestId);throw;}
        }, true);
        actions.Children.Add(issueButton);
        void CheckReviewPolicy()
        {
            bool requires=templates.SelectedValue is int tid && Convert.ToBoolean(db.Scalar("SELECT ISNULL(d.RequireReview,0) FROM dbo.Templates t LEFT JOIN dbo.DocumentTypes d ON d.Id=t.DocumentTypeId WHERE t.Id=@i",("@i",tid))??false);
            issueButton.Visibility=requires?Visibility.Collapsed:Visibility.Visible;
        }
        templates.SelectionChanged+=(_,_)=>Ui.Run(CheckReviewPolicy);
        CheckReviewPolicy();
        ReloadDefaults();
        Show(resume==null?"إصدار وثيقة":"استكمال وثيقة / معاملة "+resume.Id, "اختيار • تعبئة ديناميكية • معاينة • إصدار رسمي وأرشفة", outer);
    }
    void SavedCoursesDialog(List<Dictionary<string,string>> courses)
    {
        var w=Ui.Dialog("الدرجات المحفوظة مع المعاملة",1000,720);
        var table=new DataTable();var keys=new[]{"COURSE_YEAR","COURSE_STAGE","COURSE_SEMESTER","COURSE_NAME_AR","COURSE_SCORE","COURSE_CREDITS"};
        foreach(var key in keys)table.Columns.Add(key);
        foreach(var c in courses)table.Rows.Add(keys.Select(k=>(object)(c.GetValueOrDefault(k)??"")).ToArray());
        w.Content=Ui.Grid(table,new[]{("COURSE_YEAR","السنة"),("COURSE_STAGE","المرحلة"),("COURSE_SEMESTER","الفصل"),("COURSE_NAME_AR","المادة"),("COURSE_SCORE","الدرجة"),("COURSE_CREDITS","الوحدات")});w.ShowDialog();
    }
    void BatchPage()
    {
        user.Require("Issue.Batch");
        user.Require("Issue.Create");
        var p = new DockPanel();
        var top = new StackPanel();
        var templates = TemplateSelector();
        Ui.Label(top, "القالب", templates);
        var date = new DatePicker { SelectedDate = DateTime.Today };
        Ui.Label(top, "التاريخ", date);
        top.Children.Add(Ui.Text("حدد الطلبة باستخدام Ctrl أو Shift. تُطبق الحقول التلقائية والموقعون المرتبطون بالقالب. الحقل اليدوي المطلوب يجب أن تكون له قيمة افتراضية أو يُستكمل لكل طالب قبل الإصدار.", 14));
        var data = db.Query("SELECT s.Id,s.StudentNo,s.NameAr,d.NameAr Department,g.GPA,g.GraduationYear,CASE WHEN g.StudentId IS NULL THEN N'طالب' ELSE N'خريج' END PersonType FROM dbo.Students s LEFT JOIN dbo.Graduates g ON g.StudentId=s.Id LEFT JOIN dbo.Departments d ON d.Id=s.DepartmentId WHERE s.Active=1 ORDER BY s.NameAr");
        var grid = Ui.Grid(data, ("StudentNo", "الرقم"), ("NameAr", "الطالب"), ("Department", "القسم"), ("PersonType", "الفئة"), ("GPA", "المعدل"), ("GraduationYear", "سنة التخرج"));
        grid.SelectionMode = DataGridSelectionMode.Extended;
        var search = Ui.Input();
        Ui.Label(top, "تصفية الطلبة", search);
        void FilterBatch()
        {
            var scope=templates.SelectedValue is int tid?Db.Str(db.Scalar("SELECT PersonScope FROM dbo.Templates WHERE Id=@i",("@i",tid))):"All";
            var filtered=data.Clone();
            foreach(DataRow r in data.Rows)
                if(DocumentPolicy.AllowsPerson(scope,Db.Str(r["PersonType"])=="خريج") && r.ItemArray.Any(x=>Db.Str(x).Contains(search.Text.Trim(),StringComparison.CurrentCultureIgnoreCase)))filtered.ImportRow(r);
            grid.ItemsSource=filtered.DefaultView;
        }
        templates.SelectionChanged+=(_,_)=>Ui.Run(FilterBatch);search.TextChanged+=(_,_)=>Ui.Run(FilterBatch);FilterBatch();
        var bar = Ui.Row();
        top.Children.Add(bar);
        DockPanel.SetDock(top, Dock.Top);
        p.Children.Add(top);
        p.Children.Add(grid);
        List<IssueDraft> Prepare()
        {
            if (templates.SelectedValue is not int tid)
                throw new ArgumentException("اختر قالباً.");
            var selected = grid.SelectedItems.Cast<DataRowView>().ToArray();
            if (selected.Length == 0 || selected.Length > 100)
                throw new ArgumentException("حدد من 1 إلى 100 طالب.");
            var template = TemplateInfo.Get(db, tid);
            var defs = DynamicVariables.Load(db, tid);
            var dt = date.SelectedDate ?? DateTime.Today;
            var signers = IssueService.DefaultSigners(db, tid, dt);
            var list = new List<IssueDraft>();
            var errors = new List<string>();
            foreach (var row in selected)
                try
                {
                    int sid = Db.Id(row);
                    var source = IssueService.Sources(db, sid, signers, dt, docType: template.TypeId);
                    var vals = defs.ToDictionary(x => x.Token, x => DynamicVariables.Initial(db, x, source), StringComparer.OrdinalIgnoreCase);
                    var draft = IssueService.Draft(db, template, sid, "", dt, "", defs, vals, IssueService.Images(db, defs, signers, sid)) with { SignerIds=signers };
                    IssueService.Preview(draft, true);
                    list.Add(draft);
                }
                catch (Exception ex) { errors.Add(Db.Str(row["NameAr"]) + ": " + ex.Message); }
            if (errors.Count > 0)
                throw new ArgumentException("لم تصدر أي وثيقة:\n" + string.Join("\n", errors.Take(12)));
            return list;
        }
        bar.Children.Add(Ui.Button("فحص الدفعة ومعاينة الأولى", () => { var list = Prepare(); Ui.Info("نجح التحقق من " + list.Count + " وثيقة."); SaveDoc(IssueService.Preview(list[0], true), "Batch_preview"); }));
        bar.Children.Add(Ui.Button("حفظ الدفعة كمسودات",()=>{var list=Prepare();RequestWorkflow.SaveBatch(db,user,list);Ui.Info("تم حفظ "+list.Count+" مسودة.");RequestsPage();}));
        bar.Children.Add(Ui.Button("إصدار جماعي", () => { var list = Prepare(); if (!Ui.Confirm($"إصدار {list.Count} وثيقة وحفظها جميعاً؟")) return; var result = IssueService.Issue(db, user, list); Ui.Info("تم إصدار " + result.Count + " وثيقة ضمن معاملة واحدة."); if (user.Allows("Archive.View")) ArchivePage(); }, true));
        Show("الإصدار الجماعي", "إصدار دفعة من الطلبة بالترقيم المركزي", p);
    }
    static string SafeName(string s) => new(s.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c).ToArray());
    static bool SaveDoc(byte[] bytes, string suggested)
    {
        var ext=ExcelTemplateEngine.Extension(bytes); var dialog = new SaveFileDialog { Filter = ext==".xlsx"?"Excel (*.xlsx)|*.xlsx":"Word (*.docx)|*.docx", DefaultExt = ext, FileName = SafeName(suggested) + ext };
        if (dialog.ShowDialog() != true)
            return false;
        File.WriteAllBytes(dialog.FileName, bytes);
        if (Ui.Confirm("تم الحفظ. فتح المستند الآن؟"))
            Process.Start(new ProcessStartInfo(dialog.FileName) { UseShellExecute = true });
        return true;
    }
    void ArchivePage() => ArchivePage(null, null, null);
    void ArchivePage(DateTime? from, DateTime? to, int? department,int? onlyId=null,int? documentType=null)
    {
        user.Require("Archive.View");
        SelectNav("أرشيف الوثائق");
        var data = db.Query("SELECT d.Id,d.DocumentNo,d.StudentName,d.DepartmentName,d.GraduateYear,d.Recipient,d.IssuedLanguage,d.ProcessState,d.DocumentTypeName,d.TemplateName,d.TemplateVersion,d.IssueDate,u.DisplayName IssuedBy,d.Status,d.VoidReason FROM dbo.IssuedDocuments d JOIN dbo.AppUsers u ON u.Id=d.IssuedBy WHERE(@f IS NULL OR d.IssueDate>=@f) AND(@t IS NULL OR d.IssueDate<=@t) AND(@dep IS NULL OR d.DepartmentId=@dep) AND(@id IS NULL OR d.Id=@id) AND(@type IS NULL OR d.DocumentTypeId=@type) ORDER BY d.Id DESC", ("@f", Db.Typed(SqlDbType.Date,from)), ("@t", Db.Typed(SqlDbType.Date,to)), ("@dep", Db.Typed(SqlDbType.Int,department)),("@id",Db.Typed(SqlDbType.Int,onlyId)),("@type",Db.Typed(SqlDbType.Int,documentType)));
        var columns = new[] { ("DocumentNo", "العدد"), ("StudentName", "الطالب"), ("DepartmentName", "القسم"), ("DocumentTypeName", "النوع"), ("TemplateVersion","إصدار القالب"), ("IssueDate", "التاريخ"), ("IssuedBy", "الموظف"), ("ProcessState", "المعاملة"), ("Recipient", "الجهة"), ("GraduateYear", "التخرج"), ("IssuedLanguage", "اللغة"), ("Status", "الحالة") };
        var grid = Ui.Grid(data, columns);
        var actions = new WrapPanel();
        foreach (var column in grid.Columns)
            column.MinWidth = 115;
        ArchiveExtras(actions, grid, () => ArchivePage(from, to, department,onlyId,documentType));

        byte[] SelectedBytes() => (byte[])db.Scalar("SELECT Content FROM dbo.IssuedDocuments WHERE Id=@i", ("@i", Db.Id(Ui.Selected(grid))))!;
        void PreviewArchived(){var r=Ui.Selected(grid);var bytes=SelectedBytes();DocumentPreviewWindow(bytes,"Archive_"+SafeName(Db.Str(r["DocumentNo"]))+"_v"+Db.Str(r["TemplateVersion"]),Db.Str(r["StudentName"]),Db.Str(r["Status"])=="Void"?"وثيقة ملغاة — للرجوع التاريخي":null);db.Audit(user.Id,"Preview archived original",Db.Str(r["DocumentNo"]));}
        actions.Children.Insert(0,Ui.Button("معاينة النسخة الصادرة",PreviewArchived,true));
        grid.MouseDoubleClick+=(_,_)=>Ui.Run(PreviewArchived);
        actions.Children.Add(Ui.Button("معاينة PDF المحفوظ",()=>{var r=Ui.Selected(grid);if(db.Scalar("SELECT PdfContent FROM dbo.IssuedDocuments WHERE Id=@i",("@i",Db.Id(r))) is not byte[] pdf)throw new InvalidOperationException("لا توجد نسخة PDF محفوظة؛ عاين الملف الأصلي.");Files5.Open(pdf,"archive.pdf");}));
        void RequirePrintable()
        {
            user.Require("Archive.Print");
            if (Db.Str(Ui.Selected(grid)["Status"]) == "Void")
                throw new InvalidOperationException("لا يمكن طباعة أو تصدير وثيقة ملغاة من هذه الواجهة.");
        }
        if (user.Allows("Archive.Print"))
        {
            actions.Children.Add(Ui.Button("حفظ المستند الأصلي", () => { RequirePrintable(); var r = Ui.Selected(grid); SaveDoc(SelectedBytes(), "HucDoc_" + SafeName(Db.Str(r["DocumentNo"]))); db.Audit(user.Id, "Export original document", Db.Str(r["DocumentNo"])); }, true));
            actions.Children.Add(Ui.Button("PDF", () => { RequirePrintable(); var r = Ui.Selected(grid); var save = new SaveFileDialog { Filter = "PDF|*.pdf", FileName = "HucDoc_" + SafeName(Db.Str(r["DocumentNo"])) + ".pdf" }; if (save.ShowDialog() != true) return; var existing=db.Scalar("SELECT PdfContent FROM dbo.IssuedDocuments WHERE Id=@i",("@i",Db.Id(r))) as byte[]; if(existing!=null) File.WriteAllBytes(save.FileName,existing); else { WithTempDoc(SelectedBytes(),path=>Documents.WordPdf(path,save.FileName));var pdf=File.ReadAllBytes(save.FileName);db.Exec("UPDATE dbo.IssuedDocuments SET PdfContent=@b WHERE Id=@i AND PdfContent IS NULL",("@b",pdf),("@i",Db.Id(r))); } db.Audit(user.Id, "Export PDF", Db.Str(r["DocumentNo"])); Ui.Info("تم تصدير PDF."); }));
            actions.Children.Add(Ui.Button("طباعة", () => { RequirePrintable(); var r = Ui.Selected(grid); if (!Ui.Confirm("فتح إعدادات الطباعة؟")) return; WithTempDoc(SelectedBytes(), Documents.WordPrint); db.Audit(user.Id, "Print submitted", Db.Str(r["DocumentNo"])); Ui.Info("تم إرسال طلب الطباعة."); }));
        }
        if (user.Allows("Archive.Void"))
            actions.Children.Add(Ui.Button("إلغاء الوثيقة", () => { user.Require("Archive.Void"); var r = Ui.Selected(grid); if (Db.Str(r["Status"]) == "Void") return; string reason = Ui.Prompt("إلغاء وثيقة", "سبب الإلغاء"); if (string.IsNullOrWhiteSpace(reason)) return; using var c = db.Open(); using var t = c.BeginTransaction(); using var cmd = Db.Command(c, "UPDATE dbo.IssuedDocuments SET Status=N'Void',VoidReason=@r WHERE Id=@i AND Status=N'Issued'", t, ("@r", reason), ("@i", Db.Id(r))); if (cmd.ExecuteNonQuery() != 1) throw new InvalidOperationException("الحالة تغيرت."); Db.Audit(c, t, user.Id, "Void document", Db.Str(r["DocumentNo"])); t.Commit(); ArchivePage(from, to, department,onlyId,documentType); }));
        actions.Children.Add(Ui.Button("تفاصيل الوثيقة", () => { var r = Ui.Selected(grid); var w = Ui.Dialog("تفاصيل الوثيقة", 780, 680); var info = new StackPanel(); foreach (DataColumn c in data.Columns) info.Children.Add(Ui.Text(c.ColumnName + ": " + Db.Str(r[c.ColumnName]), 14)); var json = Db.Str(db.Scalar("SELECT SnapshotJson FROM dbo.IssuedDocuments WHERE Id=@i", ("@i", Db.Id(r)))); info.Children.Add(new TextBox { Text = json, IsReadOnly = true, TextWrapping = TextWrapping.Wrap, AcceptsReturn = true, Height = 230, VerticalScrollBarVisibility = ScrollBarVisibility.Auto }); w.Content = new ScrollViewer { Content = info, Margin = new Thickness(20) }; w.ShowDialog(); }));
        if (user.Allows("Reports.View"))
            actions.Children.Add(Ui.Button("Excel", () => ExportGrid(grid, columns, "Archive")));
        var dock = new DockPanel();
        var filters = new WrapPanel();
        var f = new DatePicker { SelectedDate = from, Width = 155 };
        var t2 = new DatePicker { SelectedDate = to, Width = 155 };
        var dep = Choices(LookupChoices(db.Query("SELECT Id,NameAr Label FROM dbo.Departments ORDER BY NameAr")), department);
        var docType=Choices(LookupChoices(db.Query("SELECT Id,NameAr Label FROM dbo.DocumentTypes ORDER BY NameAr")),documentType);
        foreach (var (label, control) in new (string, UIElement)[] { ("من تاريخ", f), ("إلى تاريخ", t2), ("القسم", dep),("نوع الوثيقة",docType) })
        {
            var x = new StackPanel { Margin = new Thickness(5) };
            Ui.Label(x, label, control);
            filters.Children.Add(x);
        }
        filters.Children.Add(Ui.Button("تصفية", () => { if (f.SelectedDate > t2.SelectedDate) throw new ArgumentException("الفترة غير صحيحة."); ArchivePage(f.SelectedDate, t2.SelectedDate, dep.SelectedValue as int?,null,docType.SelectedValue as int?); }, true));
        filters.Children.Add(Ui.Button("عرض كل الأرشيف", ArchivePage));
        if(onlyId!=null)filters.Children.Add(Ui.Button("العودة إلى المعاملات",RequestsPage));
        DockPanel.SetDock(filters, Dock.Top);
        dock.Children.Add(filters);
        dock.Children.Add(TableLayout(grid, data, actions));
        if(onlyId!=null&&data.Rows.Count>0){grid.Loaded+=(_,_)=>{if(grid.SelectedItem==null&&grid.Items.Count>0)grid.SelectedIndex=0;};}
        Show("أرشيف الوثائق الصادرة", "بحث بالعدد والاسم والتاريخ والقسم • نسخ نهائية محفوظة", dock);
    }
    static void WithTempDoc(byte[] bytes, Action<string> call)
    {
        var dir = Path.Combine(Path.GetTempPath(), "HucDoc_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var path = Path.Combine(dir, "document"+ExcelTemplateEngine.Extension(bytes));
            File.WriteAllBytes(path, bytes);
            call(path);
        }
        finally { try { Directory.Delete(dir, true); } catch { } }
    }
}
