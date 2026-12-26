using System.Data;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace HucDoc;

public partial class MainWindow
{
    void MapFields(int templateId,int? deactivateOnPublishId=null,int? previousVersion=null)
    {
        user.Require("Templates.Edit");
        var t = db.Query("SELECT Name,VersionNo,Content,BoundContent,Active FROM dbo.Templates WHERE Id=@i AND Removed=0", ("@i", templateId));
        if (t.Rows.Count != 1)
            throw new InvalidOperationException("القالب غير موجود.");
        var record = t.Rows[0];
        var original = (byte[])record["Content"];
        var working = record["BoundContent"] as byte[] ?? original;
        if(ExcelTemplateEngine.IsExcel(working)){ExcelMapFields(templateId,deactivateOnPublishId,previousVersion,record);return;}
        int version = (int)record["VersionNo"];
        var defs = DynamicVariables.Load(db, templateId);
        var sources = Documents.AllSources(db);
        sources.Add(new Choice("linked", "ربط بحقل آخر"));
        var locations = Documents.InspectBindings(working);
        void Discover()
        {
            foreach (var key in locations.Keys.Where(k => !Documents.CourseToken(k)))
                if (!defs.Any(d => d.Token.Equals(key, StringComparison.OrdinalIgnoreCase)))
                {
                    var labels = Documents.BindingLabels(working);
                    var d = Definition.New(key, defs.Count);
                    defs.Add(d with
                    {
                        Label = labels.GetValueOrDefault(key) ?? d.Label
                    });
                }
        }
        Discover();
        WordEditingSession session = new(working);
        try
        {
            var workArea = SystemParameters.WorkArea;
            var w = Ui.Dialog("HucDoc | جلسة الربط المباشر مع Word", 480, 840);
            w.Width = Math.Min(490, workArea.Width * .48);
            w.MinWidth = Math.Min(420, w.Width);
            w.Height = Math.Min(840, workArea.Height - 12);
            w.WindowStartupLocation = WindowStartupLocation.Manual;
            w.Left = workArea.Right - w.Width;
            w.Top = workArea.Top + 6;
            w.Topmost = true;
            var root = new DockPanel { Margin = new Thickness(14), FlowDirection = FlowDirection.RightToLeft };
            var top = new StackPanel();
            var heading = Ui.Text(Db.Str(record["Name"]), 20, true);
            heading.Margin = new Thickness(0, 0, 0, 5);
            top.Children.Add(heading);
            top.Children.Add(Ui.Text("جلسة Word المباشرة", 15, true));
            top.Children.Add(Ui.Text("ظلّل النص في Word، ثم اختر حقلًا من اللوحة أو أنشئ حقلًا جديدًا. النص يبقى كما هو داخل القالب.", 12));
            var message = Ui.Text(Documents.HasObsoleteMarkers(working) ? "هذا قالب قديم: استبدل النصوص الرمزية بعينات عادية في Word ثم اربطها." : "تم فتح نسخة العمل. يمكنك تحديد النص مباشرة.", 12);
            message.Foreground = Brushes.Teal;
            var wordActions = new WrapPanel();
            wordActions.Children.Add(Ui.Button("إظهار Word", () => session.Activate()));
            wordActions.Children.Add(Ui.Button("ترتيب النافذتين", () => Arrange()));
            var pin = new CheckBox { Content = "إبقاء اللوحة ظاهرة", IsChecked = true, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(5) };
            pin.Checked += (_, _) => w.Topmost = true;
            pin.Unchecked += (_, _) => w.Topmost = false;
            wordActions.Children.Add(pin);
            top.Children.Add(wordActions);
            var startActions = new WrapPanel();
            var captureButton = Ui.Button("ربط التحديد بحقل جديد", () => { }, true);
            var addButton = Ui.Button("+ حقل بدون ربط", () => { });
            startActions.Children.Add(captureButton);
            startActions.Children.Add(addButton);
            var courseButton = Ui.Button("ربط عمود درجات", () => { });
            startActions.Children.Add(courseButton);
            top.Children.Add(startActions);
            top.Children.Add(message);
            DockPanel.SetDock(top, Dock.Top);
            root.Children.Add(top);
            var bottom = new StackPanel();
            bool wasActive=Convert.ToBoolean(record["Active"]);
            var save = Ui.Button("حفظ وتفعيل القالب", () => { }, true);
            bottom.Children.Add(save);
            var saveOnly=Ui.Button(wasActive?"حفظ التعديلات (يبقى نشطاً)":"حفظ فقط دون تفعيل",()=>{});
            bottom.Children.Add(saveOnly);
            var utilities = new WrapPanel();
            var refreshButton = Ui.Button("تحديث المواضع", () => { });
            var reopenButton = Ui.Button("إعادة فتح Word", () => { });
            var resetButton = Ui.Button("استعادة الأصل", () => { });
            var cancelButton = Ui.Button("إلغاء الجلسة", () => w.Close());
            utilities.Children.Add(refreshButton);
            utilities.Children.Add(reopenButton);
            utilities.Children.Add(resetButton);
            utilities.Children.Add(cancelButton);
            bottom.Children.Add(utilities);
            bottom.Children.Add(Ui.Text("حفظ وتفعيل القالب يحفظ ملف Word والروابط ويتيح القالب للإصدار فوراً. حفظ Word وحده لا يحدّث السيرفر.", 11));
            DockPanel.SetDock(bottom, Dock.Bottom);
            root.Children.Add(bottom);
            var fieldsPanel = new DockPanel();
            var selectedTools = new StackPanel();
            var countLabel = Ui.Text("", 15, true);
            selectedTools.Children.Add(countLabel);
            var list = new ListBox { DisplayMemberPath = "Label", SelectedValuePath = "Value", MinHeight = 90, MaxHeight = 190, Margin = new Thickness(0, 4, 0, 8) };
            selectedTools.Children.Add(list);
            DockPanel.SetDock(selectedTools, Dock.Top);
            fieldsPanel.Children.Add(selectedTools);
            var props = new StackPanel();
            var selectedStatus = Ui.Text("", 12, true);
            props.Children.Add(selectedStatus);
            var label = Ui.Input();
            Ui.Label(props, "عنوان الحقل", label);
            var source = Choices(sources);
            var sourceSearch=Ui.Input();
            Ui.Label(props,"ابحث عن حقل قاعدة البيانات",sourceSearch);
            Ui.Label(props, "مصدر القيمة", source);
            var required = new CheckBox { Content = "إلزامي عند الإصدار", Margin = new Thickness(0, 4, 0, 8) };
            props.Children.Add(required);
            var defaultText = Ui.Input();
            Ui.Label(props, "قيمة افتراضية (اختياري)", defaultText);
            var bindButton = Ui.Button("ربط النص المحدد في Word بهذا الحقل", () => { }, true);
            props.Children.Add(bindButton);
            var locationActions = new WrapPanel();
            var jumpButton = Ui.Button("انتقال للموضع التالي", () => { });
            var unlinkButton = Ui.Button("فك الروابط (مع إبقاء النص)", () => { });
            locationActions.Children.Add(jumpButton);
            locationActions.Children.Add(unlinkButton);
            props.Children.Add(locationActions);
            var extras = new WrapPanel();
            var advancedButton = Ui.Button("خصائص متقدمة", () => { });
            var libraryButton = Ui.Button("من مكتبة الحقول", () => { });
            var removeButton = Ui.Button("حذف تعريف غير مرتبط", () => { });
            extras.Children.Add(advancedButton);
            extras.Children.Add(libraryButton);
            extras.Children.Add(removeButton);
            props.Children.Add(extras);
            fieldsPanel.Children.Add(new ScrollViewer { Content = props, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
            root.Children.Add(Ui.Card(fieldsPanel));
            bool loading = false, committed = false;
            string? selectedKey = null;
            int jumpIndex = 0;
            Definition? Selected() => selectedKey == null ? null : defs.FirstOrDefault(d => d.Token.Equals(selectedKey, StringComparison.OrdinalIgnoreCase));
            WordFieldLocations Count(string token) => locations.GetValueOrDefault(token) ?? new(0);
            string SourceLabel(Definition d) => sources.FirstOrDefault(x => Equals(x.Value, d.SourceKey))?.Label ?? d.SourceKey;
            string Status(Definition d)
            {
                var c = Count(d.Token);
                return c.Total == 0 ? "غير مربوط" : c.Native + " موضع Word";
            }
            void Say(string value) => message.Text = value;
            void RefreshList(string? key = null)
            {
                loading = true;
                list.ItemsSource = defs.Select(d => new Choice(d.Token, d.Label + " — " + Status(d))).ToList();
                list.SelectedValue = key ?? selectedKey;
                if (list.SelectedIndex < 0 && defs.Count > 0)
                    list.SelectedIndex = 0;
                loading = false;
                LoadField();
                countLabel.Text = "الحقول (" + defs.Count + ")  •  " + defs.Count(x => Count(x.Token).Total > 0) + " مرتبطة  |  " + locations.Keys.Count(Documents.CourseToken) + " أعمدة درجات";
            }
            void LoadField()
            {
                selectedKey = list.SelectedValue as string;
                var d = Selected();
                loading = true;
                props.IsEnabled = d != null;
                label.Text = d?.Label ?? "";
                sourceSearch.Text="";source.ItemsSource=sources;
                source.SelectedValue = d?.SourceKey ?? "manual";
                if (source.SelectedIndex < 0)
                    source.SelectedValue = "manual";
                required.IsChecked = d?.Required ?? false;
                defaultText.Text = d?.DefaultText ?? "";
                selectedStatus.Text = d == null ? "لا يوجد حقل محدد" : Status(d) + "  |  " + SourceLabel(d);
                jumpIndex = 0;
                jumpButton.IsEnabled = d != null && Count(d.Token).Native > 0;
                unlinkButton.IsEnabled = d != null && Count(d.Token).Native > 0;
                removeButton.IsEnabled = d != null && Count(d.Token).Total == 0;
                loading = false;
            }
            void Update(Func<Definition, Definition> update)
            {
                var d = Selected();
                if (loading || d == null)
                    return;
                int n = defs.FindIndex(x => x.Token.Equals(d.Token, StringComparison.OrdinalIgnoreCase));
                defs[n] = update(d) with
                {
                    VariableId = null
                };
            }
            label.TextChanged += (_, _) => Update(d => d with { Label = label.Text });
            defaultText.TextChanged += (_, _) => Update(d => d with { DefaultText = defaultText.Text });
            required.Checked += (_, _) => Update(d => d with { Required = true });
            required.Unchecked += (_, _) => Update(d => d with { Required = false });
            sourceSearch.TextChanged+=(_,_)=>{
                var selected=source.SelectedValue;var q=sourceSearch.Text.Trim();var old=loading;loading=true;
                try {source.ItemsSource=sources.Where(x=>Equals(x.Value,selected)||x.Label.Contains(q,StringComparison.CurrentCultureIgnoreCase)||Db.Str(x.Value).Contains(q,StringComparison.OrdinalIgnoreCase)).ToList();source.SelectedValue=selected;}
                finally {loading=old;}
            };
            source.SelectionChanged += (_, _) =>
            {
                if (loading)
                    return;
                string k = Db.Str(source.SelectedValue);
                Update(d => d with { SourceKey = k, DataType = k == "student.Photo" ? "image" : k == "system.IssueDate" ? "date" : k is "student.GPA" or "student.RankNo" or "student.GraduateCount" ? "number" : SignerDirectory.Slot(k)>=0 || k==DocumentPolicy.ManualSignature || d.DataType == "image" ? "text" : d.DataType });
                if (Selected() is { } d)
                    selectedStatus.Text = Status(d) + "  |  " + SourceLabel(d);
            };
            list.SelectionChanged += (_, _) => { if (!loading) LoadField(); };
            void Arrange()
            {
                w.Left = workArea.Right - w.Width;
                w.Top = workArea.Top + 6;
                try
                {
                    session.Arrange(workArea.Left, workArea.Top, Math.Max(500, workArea.Width - w.Width - 8), workArea.Height - 6);
                }
                catch { Say("يمكنك ترتيب نافذة Word واللوحة يدويًا باستخدام Windows."); }
            }
            void RefreshFromWord(string? key = null)
            {
                working = session.Snapshot();
                locations = Documents.InspectBindings(working);
                Discover();
                RefreshList(key);
            }
            Definition? CreateField(string? sample)
            {
                var popup = Ui.Dialog(sample == null ? "حقل جديد" : "ربط تحديد Word بحقل جديد", 565, 675);
                var panel = new StackPanel();
                if (sample != null)
                {
                    panel.Children.Add(Ui.Text("النص المحدد", 12, true));
                    panel.Children.Add(new TextBox { Text = sample, IsReadOnly = true, TextWrapping = TextWrapping.Wrap, MaxHeight = 82, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
                }
                var src = Choices(sources.Where(x => !Equals(x.Value, "linked") && !Equals(x.Value, "gender")), "manual");
                var name = Ui.Input();
                var req = new CheckBox { Content = "حقل إلزامي", IsChecked = true };
                panel.Children.Add(SourcePicker(sources.Where(x => !Equals(x.Value, "linked") && !Equals(x.Value, "gender")),src));
                Ui.Label(panel, "اسم الحقل (مثلاً اسم الطالب)", name);
                panel.Children.Add(req);
                src.SelectionChanged += (_, _) => { if (src.SelectedItem is Choice c && Db.Str(c.Value) != "manual" && Db.Str(c.Value) != "constant") name.Text = Db.Str(c.Value).Contains(".NameAndTitle") ? "مسؤول" : c.Label; };
                Definition? result = null;
                Ui.SetDialog(popup, panel, sample == null ? "إضافة الحقل" : "ربط النص", () =>
                {
                    string k = Db.Str(src.SelectedValue);
                    string token = "F_" + Guid.NewGuid().ToString("N")[..16];
                    string dt = k == "student.Photo" ? "image" : k == "system.IssueDate" ? "date" : k is "student.GPA" or "student.RankNo" or "student.GraduateCount" ? "number" : "text";
                    var d = Definition.New(token, defs.Count) with
                    {
                        Label = name.Text.Trim(),
                        SourceKey = k,
                        DataType = dt,
                        Language = k.EndsWith("En") ? "en" : k.EndsWith("Ar") ? "ar" : "bi",
                        Required = k != "student.Photo" && req.IsChecked == true
                    };
                    d=DynamicVariables.WithoutSignature(d);
                    DynamicVariables.Validate(d);
                    result = d;
                });
                return popup.ShowDialog() == true ? result : null;
            }
            void BindCaptured(WordEditingSession.CapturedSelection captured, Definition field)
            {
                DynamicVariables.Validate(field);
                working = session.Bind(captured, field);
                locations = Documents.InspectBindings(working);
                if (!defs.Any(x => x.Token.Equals(field.Token, StringComparison.OrdinalIgnoreCase)))
                    defs.Add(field);
                Discover();
                RefreshList(field.Token);
                string sample = captured.Text.Length > 60 ? captured.Text[..60] + "…" : captured.Text;
                Say("تم ربط «" + sample + "» — " + Count(field.Token).Total + " موضع.");
            }
            void AddAndBind()
            {
                using var captured = session.Capture();
                var d = CreateField(captured.Text);
                if (d != null)
                    BindCaptured(captured, d);
            }
            void AddOnly()
            {
                var d = CreateField(null);
                if (d == null)
                    return;
                defs.Add(d);
                RefreshList(d.Token);
                Say("أضيف الحقل. ظلّل النص في Word ثم اضغط ربط النص المحدد.");
            }
            void BindExisting()
            {
                var d = Selected() ?? throw new ArgumentException("اختر حقلاً أو أضف حقلاً جديداً.");
                using var captured = session.Capture();
                BindCaptured(captured, d);
            }
            void BindCourse()
            {
                using var captured = session.Capture();
                var popup = Ui.Dialog("حقل من صف درجات الطالب", 480, 480);
                var p = new StackPanel();
                var names = new[] { "العام الدراسي", "المرحلة", "الفصل", "رمز المادة", "اسم المادة عربي", "اسم المادة English", "الوحدات", "الدرجة", "التقدير عربي", "التقدير English", "الدور", "حالة المادة", "الملاحظات والرموز" };
                var c = Choices(Documents.CourseTokens.Select((key, i) => new Choice(key, names[i])));
                Ui.Label(p, "مصدر البيانات المتكرر", c);
                var stage = new TextBox();
                var term = new TextBox();
                Ui.Label(p, "المرحلة كما في المواد (فارغ للكل)", stage);
                Ui.Label(p, "الفصل كما في المواد (فارغ للكل)", term);
                p.Children.Add(Ui.Text("يكفي تحديد التصفية بعمود واحد لكل صف متكرر.", 13));
                Ui.SetDialog(popup, p, "ربط العمود", () => { if (c.SelectedValue == null) throw new ArgumentException("اختر عمود درجات."); });
                if (popup.ShowDialog() != true)
                    return;
                var key = Db.Str(c.SelectedValue);
                if (!session.IsTableSelection(captured))
                    throw new ArgumentException("حدد النص داخل خلية من صف الدرجات في Word.");
                var suffix = stage.Text.Trim() == "" && term.Text.Trim() == "" ? "" : "." + stage.Text.Trim() + "." + term.Text.Trim();
                if (suffix.Count(ch => ch == '.') > 2)
                    throw new ArgumentException("استخدم اسم مرحلة وفصل بدون نقاط.");
                Documents.WordTag(key + suffix);
                working = session.Bind(captured, Definition.New(key + suffix) with
                {
                    Label = names[Array.IndexOf(Documents.CourseTokens, key)]
                });
                locations = Documents.InspectBindings(working);
                RefreshList();
                Say("تم ربط عمود الدرجات. سيكرر النظام الصف عند الإصدار.");
            }
            void Advanced()
            {
                var d = Selected() ?? throw new ArgumentException("اختر الحقل.");
                var updated = EditDefinitionDialog(d, templateId, defs);
                if (updated == null)
                    return;
                // The token is the persistent identity of a field; never rename it through metadata editing.
                defs[defs.FindIndex(x => x.Token.Equals(d.Token, StringComparison.OrdinalIgnoreCase))] = updated with
                {
                    Token = d.Token
                };
                RefreshList(d.Token);
            }
            void FromLibrary()
            {
                var d = Selected() ?? throw new ArgumentException("اختر الحقل أولاً.");
                var library = DynamicVariables.Library(db);
                if (library.Count == 0)
                    throw new ArgumentException("لا توجد تعريفات نشطة في المكتبة.");
                var popup = Ui.Dialog("تعريف جاهز من المكتبة", 530, 280);
                var p = new StackPanel();
                var combo = Choices(library.Select(x => new Choice(x.Id, x.Label)));
                Ui.Label(p, "تعريف الحقل", combo);
                Ui.SetDialog(popup, p, "تطبيق", () => { if (combo.SelectedValue is not int id) throw new ArgumentException("اختر تعريفاً."); var item = library.Single(x => x.Id == id); defs[defs.FindIndex(x => x.Token.Equals(d.Token, StringComparison.OrdinalIgnoreCase))] = item with { Id = d.Id, VariableId = id, Token = d.Token, SortOrder = d.SortOrder }; });
                if (popup.ShowDialog() == true)
                    RefreshList(d.Token);
            }
            void Unlink()
            {
                var d = Selected() ?? throw new ArgumentException("اختر الحقل.");
                RefreshFromWord(d.Token);
                if (Count(d.Token).Native == 0)
                {
                    Say("لا يوجد ربط Word مباشر لهذا الحقل.");
                    return;
                }
                if (!Ui.Confirm("فك ربط " + Count(d.Token).Native + " موضع لهذا الحقل مع إبقاء النص كما هو في Word؟"))
                    return;
                working = session.RemoveNative(d.Token);
                locations = Documents.InspectBindings(working);
                Discover();
                RefreshList(d.Token);
                Say("تم فك المواضع المباشرة. يمكن إعادة الربط أو حذف تعريف الحقل إذا لم يعد مستخدماً.");
            }
            void Remove()
            {
                var d = Selected() ?? throw new ArgumentException("اختر الحقل.");
                RefreshFromWord(d.Token);
                if (Count(d.Token).Total > 0)
                    throw new InvalidOperationException("ما زال للحقل موضع في Word. فك الربط أولاً.");
                if (defs.Any(x => x.LinkedToken.Equals(d.Token, StringComparison.OrdinalIgnoreCase) || System.Text.RegularExpressions.Regex.Matches(x.Expression, @"\[([^\]]+)\]").Cast<System.Text.RegularExpressions.Match>().Any(m => m.Groups[1].Value.Equals(d.Token, StringComparison.OrdinalIgnoreCase))))
                    throw new InvalidOperationException("الحقل مستخدم في ربط أو حساب حقل آخر.");
                if (Ui.Confirm("حذف تعريف الحقل " + d.Label + "؟"))
                {
                    defs.Remove(d);
                    RefreshList();
                    Say("تم حذف التعريف غير المرتبط.");
                }
            }
            void ValidateDependencies()
            {
                foreach (var d in defs)
                    DynamicVariables.Validate(d);
                var map = defs.ToDictionary(x => x.Token, StringComparer.OrdinalIgnoreCase);
                var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                var chain = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                void Visit(string key)
                {
                    if (visited.Contains(key))
                        return;
                    if (!map.TryGetValue(key, out var d))
                        throw new ArgumentException("حقل مرتبط مفقود: " + key);
                    if (!chain.Add(key))
                        throw new ArgumentException("ارتباط دائري: " + key);
                    if (d.SourceKey == "linked" || d.DataType == "conditional")
                        Visit(d.LinkedToken);
                    if (d.DataType == "calculated")
                        foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(d.Expression, @"\[([^\]]+)\]"))
                            Visit(m.Groups[1].Value);
                    chain.Remove(key);
                    visited.Add(key);
                }
                foreach (var d in defs)
                    Visit(d.Token);
            }
            void Save(bool publish)
            {
                RefreshFromWord();
                if (Documents.HasObsoleteMarkers(working))
                    throw new ArgumentException("استبدل النصوص الرمزية القديمة بنصوص عادية واربطها في Word أولاً.");
                if (locations.Count == 0)
                    throw new ArgumentException("لا توجد مواضع ديناميكية في القالب. اربط الحقول أولاً.");
                var unbound = defs.Where(x => Count(x.Token).Total == 0).Select(x => x.Label).ToArray();
                if (unbound.Length > 0)
                    throw new ArgumentException("اربط الحقول غير المرتبطة أو احذف تعريفاتها قبل الحفظ: " + string.Join("، ", unbound));
                ValidateDependencies();
                foreach (var d in defs)
                    if (Count(d.Token).Native > 0)
                        session.UpdateTitle(d);
                working = session.Snapshot();
                locations = Documents.InspectBindings(working);
                var savedTokens = locations.Keys.Where(k => !Documents.CourseToken(k)).ToHashSet(StringComparer.OrdinalIgnoreCase);
                if (!savedTokens.SetEquals(defs.Select(x => x.Token)))
                    throw new InvalidDataException("تغيرت مواضع الحقول أثناء الحفظ. حدّثها وحاول ثانية.");
                // SQL bytes + mappings are committed atomically; optimistic version check avoids lost LAN edits.
                using var c = db.Open();
                using var tx = c.BeginTransaction(IsolationLevel.Serializable);
                var current=TemplatePublication.ReadLocked(c,tx,templateId,version);
                TemplatePublication.Validate(working,defs,!publish||Convert.ToBoolean(current["TypeActive"]));
                // Saving without publication preserves the current server-side active flag.
                SnapshotTemplate(c, tx, templateId);
                using (var cmd = Db.Command(c, "UPDATE dbo.Templates SET BoundContent=@b,VersionNo=VersionNo+1,Active=CASE WHEN @publish=1 THEN 1 ELSE Active END WHERE Id=@i AND VersionNo=@v AND Removed=0", tx, ("@b", working), ("@i", templateId), ("@v", version),("@publish",publish)))
                    if (cmd.ExecuteNonQuery() != 1)
                        throw new InvalidOperationException("عدل موظف آخر القالب. لن تستبدل نسخته؛ أعد فتح القالب.");
                using (var cmd = Db.Command(c, "DELETE dbo.TemplateVariables WHERE TemplateId=@i", tx, ("@i", templateId)))
                    cmd.ExecuteNonQuery();
                int order = 0;
                foreach (var d in defs)
                    DynamicVariables.InsertMapping(c, tx, templateId, d with
                    {
                        SortOrder = order++
                    });
                if(publish&&deactivateOnPublishId is int oldId&&previousVersion is int oldVersion&&oldId!=templateId)
                {
                    using var deactivate=Db.Command(c,"UPDATE dbo.Templates SET Active=0 WHERE Id=@i AND Removed=0 AND VersionNo=@v",tx,("@i",oldId),("@v",oldVersion));
                    if(deactivate.ExecuteNonQuery()!=1)throw new InvalidOperationException("تغيرت النسخة السابقة. أعد فتح القالب دون تعطيلها؛ لم يحفظ أي تغيير.");
                    Db.Audit(c,tx,user.Id,"Disable replaced template",oldId.ToString());
                }
                Db.Audit(c, tx, user.Id, publish?"Save native Word bindings and publish":"Save native Word bindings", templateId.ToString());
                tx.Commit();
                committed = true;
                w.DialogResult = true;
            }
            void Reopen()
            {
                if (session.IsOpen)
                {
                    session.Activate();
                    return;
                }
                if (!Ui.Confirm("إعادة فتح آخر نسخة محفوظة محلياً في Word؟ التعديلات التي لم يحفظها Word لا تُستعاد."))
                    return;
                var saved = session.ReadLastLocalCopy();
                var inspected = Documents.InspectBindings(saved);
                var next = new WordEditingSession(saved);
                session.Dispose();
                session = next;
                working = saved;
                locations = inspected;
                Discover();
                RefreshList();
                Arrange();
                Say("أُعيد فتح نسخة العمل. لم تُحفظ في SQL بعد.");
            }
            void Reset()
            {
                if (!Ui.Confirm("استعادة ملف Word الأصلي وإلغاء روابط نسخة العمل غير الموجودة في الأصل؟ لن يتغير القالب المحفوظ قبل الضغط على حفظ القالب."))
                    return;
                var next = new WordEditingSession(original);
                session.Dispose();
                session = next;
                working = original;
                locations = Documents.InspectBindings(working);
                defs = defs.Where(d => Count(d.Token).Total > 0).ToList();
                Discover();
                RefreshList();
                Arrange();
                Say("تم استعادة الأصل في جلسة العمل فقط.");
            }
            courseButton.Command = new ViewModels.RelayCommand(BindCourse);
            captureButton.Command = new ViewModels.RelayCommand(AddAndBind);
            addButton.Command = new ViewModels.RelayCommand(AddOnly);
            bindButton.Command = new ViewModels.RelayCommand(BindExisting);
            advancedButton.Command = new ViewModels.RelayCommand(Advanced);
            libraryButton.Command = new ViewModels.RelayCommand(FromLibrary);
            unlinkButton.Command = new ViewModels.RelayCommand(Unlink);
            removeButton.Command = new ViewModels.RelayCommand(Remove);
            jumpButton.Command = new ViewModels.RelayCommand(() => { var d = Selected() ?? throw new ArgumentException("اختر الحقل."); session.JumpTo(d.Token, jumpIndex++); });
            refreshButton.Command = new ViewModels.RelayCommand(() => { RefreshFromWord(); Say("تم تحديث عدد المواضع من ملف Word."); });
            reopenButton.Command = new ViewModels.RelayCommand(Reopen);
            resetButton.Command = new ViewModels.RelayCommand(Reset);
            save.Command = new ViewModels.RelayCommand(()=>Save(true));
            saveOnly.Command = new ViewModels.RelayCommand(()=>Save(false));
            w.Loaded += (_, _) => Arrange();
            w.Closing += (_, e) => { if (!committed && !Ui.Confirm("إلغاء الجلسة؟ كل تغييرات Word والحقول منذ آخر حفظ في SQL ستُترك دون حفظ.")) e.Cancel = true; };
            RefreshList();
            w.Content = root;
            w.ShowDialog();
        }
        finally { session.Dispose(); }
        TemplatesPage();
    }
}
