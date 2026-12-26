using System.Data;
using System.Globalization;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;

namespace HucDoc;

public partial class MainWindow
{
    static readonly string[] RequestStates={"Draft","Preparing","Review","Reviewed","Returned","Rejected","Cancelled","Issued"};
    static Brush RequestBrush(string hex)=>(Brush)new BrushConverter().ConvertFromString(hex)!;
    static (string Background,string Foreground) RequestColor(string state)=>state switch
    {
        "Draft" or "Preparing"=>("#EAF0FF","#25439B"),
        "Review" or "Reviewed"=>("#FFF2D9","#865307"),
        "Returned"=>("#FFF0DA","#9B4B08"),
        "Issued"=>("#E3F6EC","#167347"),
        "Rejected" or "Cancelled"=>("#FCE7EC","#A41F3B"),
        _=>("#F0F1F4","#545B67")
    };
    static Border RequestBadge(string state,string? text=null)
    {
        var (bg,fg)=RequestColor(state);
        var label=Ui.Text(text??WorkflowPolicy.Label(state),13,true);
        label.Foreground=RequestBrush(fg);label.Margin=new Thickness(0);
        return new Border{Background=RequestBrush(bg),CornerRadius=new CornerRadius(8),Padding=new Thickness(10,5,10,5),HorizontalAlignment=HorizontalAlignment.Left,Child=label};
    }
    static string RequestStamp(object value)=>value is DateTime dt?DateTime.SpecifyKind(dt,DateTimeKind.Utc).ToLocalTime().ToString("yyyy-MM-dd HH:mm",CultureInfo.InvariantCulture):"—";
    void RequireRequests(){if(!user.Allows("Issue.Create")&&!user.Allows("Issue.Review")&&!user.Allows("Issue.Approve"))throw new InvalidOperationException("لا توجد صلاحية معاملات الوثائق.");}
    const string RequestSelect=@"SELECT r.Id,r.TemplateId,r.PersonName,COALESCE(d.TemplateName,t.Name) TemplateName,r.Status,u.DisplayName,r.UpdatedAt,r.CreatedAt,r.CreatedBy,r.Revision,r.Reason,r.IssuedId,COALESCE(d.DocumentNo,N'') DocumentNo,COALESCE(d.ProcessState,N'') ProcessState,COALESCE(d.Status,N'') ArchiveStatus,COALESCE(dt.RequireReview,0) RequireReview,cu.DisplayName ChangedByName
 FROM dbo.DocumentRequests r JOIN dbo.Templates t ON t.Id=r.TemplateId
 JOIN dbo.AppUsers u ON u.Id=r.CreatedBy JOIN dbo.AppUsers cu ON cu.Id=r.ChangedBy
 LEFT JOIN dbo.IssuedDocuments d ON d.Id=r.IssuedId LEFT JOIN dbo.DocumentTypes dt ON dt.Id=t.DocumentTypeId
 WHERE (@all=1 OR r.CreatedBy=@u)";
    bool CanSeeAllRequests=>user.Allows("Issue.Review")||user.Allows("Issue.Approve");
    DataTable RequestRows(int? id=null)
    {
        RequireRequests();
        return db.Query(RequestSelect+" AND (@id IS NULL OR r.Id=@id) ORDER BY r.UpdatedAt DESC,r.Id DESC",("@all",CanSeeAllRequests),("@u",user.Id),("@id",Db.Typed(System.Data.SqlDbType.Int,id)));
    }
    DataRow RequestRow(int id)=>RequestRows(id).Rows.Cast<DataRow>().SingleOrDefault()??throw new InvalidOperationException("المعاملة غير متاحة أو ليس لديك صلاحية فتحها.");
    IssueDraft LoadRequest(DataRow row)
    {
        var owner=(int)row["CreatedBy"];
        if(!RequestWorkflow.CanSee(user,owner))throw new InvalidOperationException("غير مخول.");
        var json=db.Scalar("SELECT Payload FROM dbo.DocumentRequests WHERE Id=@i AND Revision=@r AND (@all=1 OR CreatedBy=@u)",("@i",row["Id"]),("@r",row["Revision"]),("@all",CanSeeAllRequests),("@u",user.Id)) as string;
        if(json==null)throw new InvalidOperationException("تغيرت المعاملة. حدّث القائمة وأعد فتحها.");
        try{return JsonSerializer.Deserialize<IssueDraft>(json)??throw new InvalidOperationException("لا توجد بيانات محفوظة.");}
        catch(JsonException e){throw new InvalidOperationException("تعذرت قراءة بيانات المعاملة المحفوظة. لم تُعدّل أي بيانات.",e);}
    }
    byte[] RequestContent(DataRow row,out string name,out string? warning)
    {
        warning=null;
        var id=(int)row["Id"];
        var state=Db.Str(row["Status"]);
        name="HucDoc_Request_"+id;
        if(!WorkflowPolicy.CanPreview(RequestWorkflow.CanSee(user,(int)row["CreatedBy"]),state,user.Allows("Archive.View")))throw new InvalidOperationException("معاينة النسخة الصادرة تتطلب صلاحية الأرشيف.");
        if(state=="Issued")
        {
            if(row["IssuedId"] is not int issued)throw new InvalidOperationException("المعاملة صادرة لكن رابط الأرشيف غير موجود. راجع المسؤول.");
            var bytes=db.Scalar("SELECT Content FROM dbo.IssuedDocuments WHERE Id=@i",("@i",issued)) as byte[];
            if(bytes==null||bytes.Length==0)throw new InvalidOperationException("ملف الوثيقة الصادرة غير موجود في الأرشيف.");
            name="HucDoc_"+SafeName(Db.Str(row["DocumentNo"]));
            if(Db.Str(row["ArchiveStatus"])=="Void")warning="الوثيقة ملغاة رسمياً — المعاينة للرجوع التاريخي فقط.";
            db.Audit(user.Id,"Preview archived original",Db.Str(row["DocumentNo"]));
            return bytes;
        }
        warning="معاينة قبل الإصدار";
        return IssueService.DraftPreview(LoadRequest(row));
    }
    void PreviewRequest(int id)
    {
        var row=RequestRow(id);
        var bytes=RequestContent(row,out var name,out var warning);
        var issued=Db.Str(row["Status"])=="Issued";
        Action? pdf=null;
        if(issued&&row["IssuedId"] is int archiveId)
        {
            var stored=db.Scalar("SELECT PdfContent FROM dbo.IssuedDocuments WHERE Id=@i",("@i",archiveId)) as byte[];
            if(stored is {Length:>0})pdf=()=>Files5.Open(stored,"HucDoc_archived.pdf");
        }
        DocumentPreviewWindow(bytes,name,Db.Str(row["PersonName"])+" • "+WorkflowPolicy.Label(Db.Str(row["Status"])),warning,pdf);
    }
    void OpenRequestForm(int id)
    {
        var row=RequestRow(id);var state=Db.Str(row["Status"]);var owner=(int)row["CreatedBy"];
        var draft=LoadRequest(row);
        bool viewOnly=!RequestWorkflow.CanEdit(user,owner,state);
        if(state=="Issued")
        {
            var number=Db.Str(row["DocumentNo"]);
            // The archive stores the final evaluated field values, not merely the pre-issue form.
            if(user.Allows("Archive.View")&&row["IssuedId"] is int archived)
            {
                var snapshot=db.Scalar("SELECT SnapshotJson FROM dbo.IssuedDocuments WHERE Id=@i",("@i",archived)) as string;
                if(!string.IsNullOrWhiteSpace(snapshot))
                {
                    try
                    {
                        using var json=JsonDocument.Parse(snapshot);
                        if(json.RootElement.TryGetProperty("Fields",out var values))
                        {
                            var final=values.Deserialize<Dictionary<string,string>>();
                            if(final!=null)draft=draft with{Values=final};
                        }
                    }
                    catch(JsonException){/* older snapshots can still be viewed using their saved form */}
                }
            }
            draft=draft with{ManualNumber=number};
        }
        var request=new ResumeRequest(id,owner,state,(byte[])row["Revision"],draft,viewOnly,()=>PreviewRequest(id),()=>RequestsWorkspace(id));
        IssuePage(draft.StudentId,draft.Template.Id,request);
    }
    void RequestHistory(int id)
    {
        var row=RequestRow(id);
        var h=db.Query("SELECT e.State,e.Reason,e.HappenedAt,u.DisplayName FROM dbo.RequestEvents e JOIN dbo.AppUsers u ON u.Id=e.ByUser WHERE e.RequestId=@i ORDER BY e.Id DESC",("@i",id));
        var win=Ui.Dialog("سجل المعاملة #"+id,830,700);
        var root=new DockPanel{Margin=new Thickness(18)};
        var heading=Ui.Text(Db.Str(row["PersonName"]),22,true);DockPanel.SetDock(heading,Dock.Top);root.Children.Add(heading);
        var timeline=new StackPanel();
        foreach(DataRow r in h.Rows)
        {
            var body=new StackPanel();
            body.Children.Add(RequestBadge(Db.Str(r["State"])));
            body.Children.Add(Ui.Text(Db.Str(r["DisplayName"])+"  •  "+RequestStamp(r["HappenedAt"]),14,true));
            var reason=Db.Str(r["Reason"]);if(reason!="")body.Children.Add(Ui.Text(reason,13));
            timeline.Children.Add(Ui.Card(body));
        }
        if(h.Rows.Count==0)timeline.Children.Add(Ui.Text("لا يوجد سجل أحداث محفوظ لهذه المعاملة."));
        var close=Ui.Button("إغلاق",win.Close);DockPanel.SetDock(close,Dock.Bottom);root.Children.Add(close);
        root.Children.Add(Ui.Scroll(timeline));win.Content=root;win.ShowDialog();
    }
    void RequestsPage()=>RequestsWorkspace(null);
    // One compact work queue with visible status, filters and contextual actions — not a row of unrelated commands.
    void RequestsWorkspace(int? focus)
    {
        RequireRequests();
        SelectNav("معاملات الوثائق");
        var data=RequestRows();
        data.Columns.Add("StatusLabel",typeof(string));data.Columns.Add("UpdatedLabel",typeof(string));data.Columns.Add("StateColor",typeof(string));data.Columns.Add("StateBackground",typeof(string));
        foreach(DataRow r in data.Rows){
            var state=Db.Str(r["Status"]);r["StatusLabel"]=WorkflowPolicy.Label(state);r["UpdatedLabel"]=RequestStamp(r["UpdatedAt"]);
            var colors=RequestColor(state);r["StateColor"]=colors.Foreground;r["StateBackground"]=colors.Background;
        }
        var root=new Grid{FlowDirection=FlowDirection.RightToLeft};
        root.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});root.RowDefinitions.Add(new RowDefinition{Height=new GridLength(1,GridUnitType.Star)});
        var header=new StackPanel();
        var groups=new WrapPanel{Margin=new Thickness(0,0,0,7)};
        var filters=new WrapPanel{VerticalAlignment=VerticalAlignment.Center};
        string group="all";
        var buttons=new Dictionary<string,Button>();
        var search=Ui.Input();search.Width=245;search.Margin=new Thickness(4);search.ToolTip="الاسم، رقم المعاملة، نوع الوثيقة، العدد الرسمي أو الموظف";
        var scope=Choices(new[]{new Choice("all","كل المعاملات المتاحة"),new Choice("mine","معاملاتي فقط")});scope.Width=178;scope.Margin=new Thickness(4);
        if(!CanSeeAllRequests)scope.Visibility=Visibility.Collapsed;
        var stateFilter=Choices(new[]{new Choice("all","كل الحالات")}.Concat(RequestStates.Select(x=>new Choice(x,WorkflowPolicy.Label(x)))));stateFilter.Width=170;stateFilter.Margin=new Thickness(4);
        var grid=Ui.Grid(data,("Id","المعاملة"),("PersonName","صاحب الوثيقة"),("TemplateName","الوثيقة"),("StatusLabel","الحالة"),("DocumentNo","العدد الرسمي"),("DisplayName","الموظف"),("UpdatedLabel","آخر تحديث"));
        grid.Margin=new Thickness(0);grid.RowHeight=51;grid.SelectionUnit=DataGridSelectionUnit.FullRow;grid.MinHeight=100;
        double[] widths={0.65,1.9,1.8,1.25,1.25,1.0,1.4};for(int i=0;i<grid.Columns.Count;i++){grid.Columns[i].Width=new DataGridLength(widths[i],DataGridLengthUnitType.Star);grid.Columns[i].MinWidth=i==0?76:95;}
        var colored=new DataGridTemplateColumn{Header="الحالة",MinWidth=125,Width=new DataGridLength(1.3,DataGridLengthUnitType.Star),SortMemberPath="StatusLabel"};
        var badgeFactory=new FrameworkElementFactory(typeof(Border));badgeFactory.SetValue(Border.CornerRadiusProperty,new CornerRadius(7));badgeFactory.SetValue(Border.PaddingProperty,new Thickness(7,4,7,4));badgeFactory.SetValue(FrameworkElement.MarginProperty,new Thickness(8,0,8,0));badgeFactory.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);badgeFactory.SetBinding(Border.BackgroundProperty,new Binding("[StateBackground]"));
        var textFactory=new FrameworkElementFactory(typeof(TextBlock));textFactory.SetBinding(TextBlock.TextProperty,new Binding("[StatusLabel]"));textFactory.SetBinding(TextBlock.ForegroundProperty,new Binding("[StateColor]"));textFactory.SetValue(TextBlock.FontWeightProperty,FontWeights.SemiBold);textFactory.SetValue(TextBlock.TextTrimmingProperty,TextTrimming.CharacterEllipsis);badgeFactory.AppendChild(textFactory);
        colored.CellTemplate=new DataTemplate{VisualTree=badgeFactory};grid.Columns.RemoveAt(3);grid.Columns.Insert(3,colored);
        var count=Ui.Text("",13,true);count.Margin=new Thickness(4,5,4,5);count.Foreground=RequestBrush("#687482");
        var listTop=new DockPanel{LastChildFill=true};
        var listTitle=Ui.Text("قائمة المعاملات",17,true);DockPanel.SetDock(listTitle,Dock.Right);listTop.Children.Add(listTitle);listTop.Children.Add(count);
        var listBody=new DockPanel();DockPanel.SetDock(listTop,Dock.Top);listBody.Children.Add(listTop);listBody.Children.Add(grid);
        var listCard=Ui.Card(listBody);listCard.Margin=new Thickness(0);listCard.Padding=new Thickness(12);
        var detail=new StackPanel();
        var side=Ui.Card(Ui.Scroll(detail));side.Padding=new Thickness(14);side.Margin=new Thickness(0);
        var workspace=new Grid();workspace.ColumnDefinitions.Add(new ColumnDefinition());workspace.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(345)});
        workspace.RowDefinitions.Add(new RowDefinition());workspace.RowDefinitions.Add(new RowDefinition{Height=new GridLength(0)});
        workspace.Children.Add(listCard);workspace.Children.Add(side);Grid.SetColumn(side,1);side.Margin=new Thickness(10,0,0,0);
        Grid.SetRow(workspace,1);root.Children.Add(workspace);
        void Reflow()
        {
            bool compact=workspace.ActualWidth>0&&workspace.ActualWidth<1030;
            if(compact){workspace.ColumnDefinitions[1].Width=new GridLength(0);workspace.RowDefinitions[0].Height=new GridLength(1.1,GridUnitType.Star);workspace.RowDefinitions[1].Height=new GridLength(1,GridUnitType.Star);Grid.SetColumn(side,0);Grid.SetRow(side,1);side.Margin=new Thickness(0,8,0,0);}
            else{workspace.ColumnDefinitions[1].Width=new GridLength(345);workspace.RowDefinitions[0].Height=new GridLength(1,GridUnitType.Star);workspace.RowDefinitions[1].Height=new GridLength(0);Grid.SetColumn(side,1);Grid.SetRow(side,0);side.Margin=new Thickness(10,0,0,0);}
        }
        workspace.SizeChanged+=(_,_)=>Reflow();
        int? SelectedId()=>grid.SelectedItem is DataRowView r?(int)r["Id"]:null;
        void Move(int id,string next)
        {
            var r=RequestRow(id);var owner=(int)r["CreatedBy"];var state=Db.Str(r["Status"]);
            if(!RequestWorkflow.Allows(user,owner,state,next))throw new InvalidOperationException("تغيرت الحالة أو لا تسمح صلاحياتك بهذا الإجراء. حدّث القائمة.");
            string? reason=null;
            if(next is "Returned" or "Rejected" or "Cancelled"){reason=Ui.Prompt(WorkflowPolicy.Label(next),"سبب الإجراء (إلزامي)");if(string.IsNullOrWhiteSpace(reason))return;}
            if(next is "Review" or "Reviewed") {IssueService.Preview(LoadRequest(r),true);if(!Ui.Confirm("تأكيد "+(next=="Review"?"إرسال المعاملة للتدقيق":"إتمام التدقيق")+"؟"))return;}
            RequestWorkflow.Change(db,user,id,owner,state,(byte[])r["Revision"],next,reason);RequestsWorkspace(id);
        }
        void Approve(int id)
        {
            var r=RequestRow(id);if(!WorkflowPolicy.CanApprove(user.Allows("Issue.Approve"),Db.Str(r["Status"])))throw new InvalidOperationException("يجب إتمام التدقيق أولاً.");
            var d=LoadRequest(r);if(!Ui.Confirm("اعتماد وإصدار الوثيقة الآن؟ سيخصص العدد الرسمي وتحفظ النسخة النهائية."))return;
            var result=IssueService.Issue(db,user,new[]{d},id,(byte[])r["Revision"]).Single();
            Ui.Info("تم إصدار الوثيقة: "+result.Number);RequestsWorkspace(id);
        }
        void UpdateDetail()
        {
            detail.Children.Clear();
            detail.Children.Add(Ui.Text("تفاصيل المعاملة",17,true));
            if(grid.SelectedItem is not DataRowView r){detail.Children.Add(Ui.Text(data.Rows.Count==0?"لا توجد معاملات بعد. ابدأ معاملة جديدة.":"اختر معاملة لفتح بياناتها ومعاينتها ومتابعة حالتها.",14));return;}
            int id=(int)r["Id"],owner=(int)r["CreatedBy"];var state=Db.Str(r["Status"]);bool edit=RequestWorkflow.CanEdit(user,owner,state);
            detail.Children.Add(RequestBadge(state));detail.Children.Add(Ui.Text(Db.Str(r["PersonName"]),20,true));
            detail.Children.Add(Ui.Text(Db.Str(r["TemplateName"]),14));
            var meta=new StackPanel{Margin=new Thickness(0,4,0,7)};
            void Meta(string label,string val){var p=new DockPanel{Margin=new Thickness(0,2,0,2)};var l=Ui.Text(label,12);l.Foreground=RequestBrush("#687482");l.Width=95;DockPanel.SetDock(l,Dock.Right);p.Children.Add(l);p.Children.Add(Ui.Text(val==""?"—":val,13,true));meta.Children.Add(p);}
            Meta("رقم المعاملة","#"+id);Meta("العدد الرسمي",Db.Str(r["DocumentNo"]));Meta("الموظف",Db.Str(r["DisplayName"]));Meta("آخر إجراء",Db.Str(r["ChangedByName"]));Meta("آخر تحديث",Db.Str(r["UpdatedLabel"]));
            if(state=="Issued"){Meta("متابعة الوثيقة",Db.Str(r["ArchiveStatus"])=="Void"?"ملغاة في الأرشيف":Db.Str(r["ProcessState"]));}
            detail.Children.Add(meta);
            var reason=Db.Str(r["Reason"]);if(reason!="")detail.Children.Add(new Border{Padding=new Thickness(10),CornerRadius=new CornerRadius(7),Background=RequestBrush("#FFF2D9"),Child=Ui.Text("الملاحظة: "+reason,13)});
            var primary=Ui.Button(edit?"فتح واستكمال شاشة الإصدار":"فتح شاشة البيانات (عرض فقط)",()=>OpenRequestForm(id),true);primary.Margin=new Thickness(0,6,0,4);detail.Children.Add(primary);
            bool preview=WorkflowPolicy.CanPreview(true,state,user.Allows("Archive.View"));
            if(preview)detail.Children.Add(Ui.Button(state=="Issued"?"معاينة النسخة الصادرة":"معاينة المسودة",()=>PreviewRequest(id)));
            else detail.Children.Add(Ui.Text("معاينة الملف الصادر تتطلب صلاحية عرض الأرشيف.",12));
            if(state=="Issued"&&user.Allows("Archive.View")&&r["IssuedId"] is int archivedId){
                detail.Children.Add(Ui.Button("فتح السجل في الأرشيف",()=>ArchivePage(null,null,null,archivedId)));
            }
            var separator=new Border{Height=1,Background=RequestBrush("#E7E8EC"),Margin=new Thickness(0,12,0,5)};detail.Children.Add(separator);
            detail.Children.Add(Ui.Text("الإجراءات المتاحة",14,true));
            void Action(string title,Action action,bool main=false){var b=Ui.Button(title,action,main);b.Margin=new Thickness(0,3,0,3);detail.Children.Add(b);}

            if(RequestWorkflow.Allows(user,owner,state,"Review"))Action("إرسال للتدقيق",()=>Move(id,"Review"));
            if(RequestWorkflow.Allows(user,owner,state,"Reviewed"))Action("إتمام التدقيق",()=>Move(id,"Reviewed"),true);
            if(WorkflowPolicy.CanApprove(user.Allows("Issue.Approve"),state))Action("اعتماد وإصدار رسمي",()=>Approve(id),true);
            if(RequestWorkflow.Allows(user,owner,state,"Returned"))Action("إعادة للتعديل",()=>Move(id,"Returned"));
            if(RequestWorkflow.Allows(user,owner,state,"Rejected"))Action("رفض المعاملة",()=>Move(id,"Rejected"));
            if(RequestWorkflow.Allows(user,owner,state,"Cancelled"))Action("إلغاء المعاملة",()=>Move(id,"Cancelled"));
            if(state is "Rejected" or "Cancelled" or "Issued")detail.Children.Add(Ui.Text("حالة نهائية — بيانات المعاملة محفوظة للرجوع. لا يمكن تعديلها أو إصدارها مرة أخرى.",12));
            if(state is "Review" or "Reviewed")detail.Children.Add(Ui.Text("البيانات مقفلة أثناء التدقيق؛ استخدم الإعادة للتعديل عند الحاجة.",12));
            Action("سجل الأحداث والتواريخ",()=>RequestHistory(id));
        }
        bool filtering=false;
        void Filter(bool resetSelection=false)
        {
            if(filtering)return;
            filtering=true;
            try
            {
                int? keep=resetSelection?null:SelectedId();var term=search.Text.Trim();var status=Db.Str(stateFilter.SelectedValue);
                var mine=Db.Str(scope.SelectedValue)=="mine";
                var rows=data.Clone();
                foreach(DataRow r in data.Rows)
                {
                    var st=Db.Str(r["Status"]);
                    if(mine&&(int)r["CreatedBy"]!=user.Id)continue;
                    if(group!="all"&&WorkflowPolicy.Group(st)!=group)continue;
                    if(status!="all"&&status!=""&&st!=status)continue;
                    if(term!=""&&!new[]{"Id","PersonName","TemplateName","StatusLabel","DocumentNo","DisplayName","Reason"}.Any(k=>Db.Str(r[k]).Contains(term,StringComparison.CurrentCultureIgnoreCase)))continue;
                    rows.ImportRow(r);
                }
                grid.ItemsSource=rows.DefaultView;
                var selected=rows.DefaultView.Cast<DataRowView>().FirstOrDefault(r=>(int)r["Id"]==keep);
                grid.SelectedItem=selected??rows.DefaultView.Cast<DataRowView>().FirstOrDefault();
                count.Text=rows.Rows.Count+" من "+data.Rows.Count+" معاملة";
                foreach(var (k,b) in buttons){b.Background=RequestBrush(k==group?"#FDE7EB":"#FFFFFF");b.BorderBrush=RequestBrush(k==group?"#D91F3C":"#E0E3E8");b.Foreground=RequestBrush(k==group?"#A31934":"#454A55");}
            }
            finally{filtering=false;}
            UpdateDetail();
        }
        foreach(var (key,label) in new[]{("all","الكل"),("work","مسودات وإعداد"),("review","التدقيق والاعتماد"),("issued","الصادرة"),("closed","ملغاة ومرفوضة")})
        {
            int n=data.AsEnumerable().Count(r=>key=="all"||WorkflowPolicy.Group(Db.Str(r["Status"]))==key);
            var b=Ui.Button(label+"  •  "+n,()=>{group=key;filtering=true;stateFilter.SelectedValue="all";filtering=false;Filter(true);});b.MinWidth=115;b.Margin=new Thickness(4,0,4,0);groups.Children.Add(b);buttons[key]=b;
        }
        var searchPanel=new StackPanel();searchPanel.Children.Add(Ui.Text("بحث بالاسم أو العدد",12,true));searchPanel.Children.Add(search);filters.Children.Add(searchPanel);filters.Children.Add(stateFilter);filters.Children.Add(scope);
        if(user.Allows("Issue.Create"))filters.Children.Add(Ui.Button("+ معاملة جديدة",IssuePage,true));
        filters.Children.Add(Ui.Button("تحديث",()=>RequestsWorkspace(SelectedId())));
        filters.Children.Add(Ui.Button("مسح الفلاتر",()=>{filtering=true;group="all";search.Clear();stateFilter.SelectedValue="all";scope.SelectedValue="all";filtering=false;Filter(true);}));
        header.Children.Add(groups);header.Children.Add(filters);
        var headCard=Ui.Card(header);headCard.Padding=new Thickness(10);headCard.Margin=new Thickness(0,0,0,10);root.Children.Add(headCard);
        search.TextChanged+=(_,_)=>Filter();stateFilter.SelectionChanged+=(_,_)=>{if(filtering)return;group="all";Filter();};scope.SelectionChanged+=(_,_)=>Filter();
        grid.SelectionChanged+=(_,_)=>{if(!filtering)UpdateDetail();};
        grid.MouseDoubleClick+=(_,e)=>{if(SelectedId() is int id && e.OriginalSource is DependencyObject source && FindRequestRow(source)!=null)Ui.Run(()=>OpenRequestForm(id));};
        grid.KeyDown+=(_,e)=>{if(e.Key==Key.Enter&&SelectedId() is int id){e.Handled=true;Ui.Run(()=>OpenRequestForm(id));}};
        Filter();
        if(focus is int desired){var item=grid.Items.OfType<DataRowView>().FirstOrDefault(r=>(int)r["Id"]==desired);if(item!=null){grid.SelectedItem=item;grid.ScrollIntoView(item);}}
        Show("معاملات الوثائق","متابعة المسودات والتدقيق والوثائق الصادرة من مساحة عمل واحدة",root);
    }
    static DataGridRow? FindRequestRow(DependencyObject? obj)
    {
        while(obj!=null){if(obj is DataGridRow row)return row;obj=obj is Visual||obj is System.Windows.Media.Media3D.Visual3D?VisualTreeHelper.GetParent(obj):LogicalTreeHelper.GetParent(obj);}
        return null;
    }
}
