using System.Data;
using System.Windows;
using System.Windows.Controls;
using HucDoc.ViewModels;
using System.Windows.Data;
namespace HucDoc;
public partial class MainWindow
{
    static ComboBox Choices(IEnumerable<Choice> items, object? selected = null)
    {
        var list = items.ToList();
        var c = new ComboBox { ItemsSource = list, DisplayMemberPath = "Label", SelectedValuePath = "Value", SelectedValue = selected, MinWidth = 120, IsTextSearchEnabled=true };
        if (c.SelectedIndex < 0)
            c.SelectedIndex = 0;
        return c;
    }
    static List<Choice> LookupChoices(DataTable data, string label = "Label", bool optional = true)
    {
        var list = new List<Choice>();
        if (optional)
            list.Add(new(null, "— غير محدد —"));
        foreach (DataRow row in data.Rows)
            list.Add(new(row["Id"], Db.Str(row[label])));
        return list;
    }
    void VariablesPage()
    {
        user.Require("Templates.Edit");
        var data = db.Query("SELECT v.*,r.NameAr ReferenceName,g.Label RuleName FROM dbo.Variables v LEFT JOIN dbo.ReferenceTables r ON r.Id=v.ReferenceTableId LEFT JOIN dbo.GenderRules g ON g.Id=v.GenderRuleId ORDER BY v.Token");
        var grid = Ui.Grid(data, ("Label", "العنوان"), ("DataType", "النوع"), ("Language", "اللغة"), ("SourceKey", "المصدر"), ("ReferenceName", "المرجع"), ("RuleName", "القاعدة"), ("Required", "إجباري"), ("Active", "نشط"));
        var bar = new WrapPanel();
        bar.Children.Add(Ui.Button("+ متغير جديد", () => EditDefinition(Definition.New("F_" + Guid.NewGuid().ToString("N")[..16]) with { Label = "" }, null, VariablesPage), true));
        bar.Children.Add(Ui.Button("تعديل", () => EditDefinition(Definition.Read(Ui.Selected(grid).Row), null, VariablesPage)));
        bar.Children.Add(Ui.Button("تفعيل / تعطيل", () => { var row = Ui.Selected(grid); db.Exec("UPDATE dbo.Variables SET Active=CASE WHEN Active=1 THEN 0 ELSE 1 END WHERE Id=@i", ("@i", Db.Id(row))); db.Audit(user.Id, "Toggle variable", Db.Str(row["Token"])); VariablesPage(); }));
        bar.Children.Add(Ui.Button("حذف", () => { var id = Db.Id(Ui.Selected(grid)); if (Ui.Confirm("حذف التعريف؟ إذا كان مرتبطاً بقالب يرفض الحذف.")) { db.Exec("DELETE dbo.Variables WHERE Id=@i", ("@i", id)); db.Audit(user.Id, "Delete variable", id.ToString()); VariablesPage(); } }));
        Show("مكتبة المتغيرات", "تعريفات قابلة لإعادة الاستخدام عند استيراد قوالب جديدة", TableLayout(grid, data, bar));
    }
    void EditDefinition(Definition d, int? templateId, Action reload)
    {
        var updated = EditDefinitionDialog(d, templateId);
        if (updated == null)
            return;
        DynamicVariables.Save(db, user, updated, templateId);
        reload();
    }
    Definition? EditDefinitionDialog(Definition d, int? templateId, IEnumerable<Definition>? pending = null)
    {
        user.Require("Templates.Edit");
        var w = Ui.Dialog("خصائص المتغير", 820, 860);
        var p = new StackPanel();
        var label = Ui.Input(d.Label);
        var type = Choices(new[] { new Choice("text", "نص"), new Choice("number", "رقم"), new Choice("date", "تاريخ"), new Choice("choice", "قائمة منسدلة"), new Choice("multiple", "اختيار متعدد"), new Choice("image", "صورة"), new Choice("calculated", "قيمة محسوبة"), new Choice("conditional", "نص شرطي") }, d.DataType);
        var language = Choices(new[] { new Choice("ar", "العربية"), new Choice("en", "English"), new Choice("bi", "ثنائي اللغة") }, d.Language);
        var sources = Documents.AllSources(db);
        sources.Add(new("linked", "ربط بمتغير آخر"));
        var source = Choices(sources, d.SourceKey);
        source.SelectionChanged += (_,_)=>{var k=Db.Str(source.SelectedValue);if(SignerDirectory.Slot(k)>=0||k==DocumentPolicy.ManualSignature){type.SelectedValue="text";if(k.EndsWith("Ar"))language.SelectedValue="ar";else if(k.EndsWith("En"))language.SelectedValue="en";}};
        var reference = Choices(LookupChoices(db.Query("SELECT Id,NameAr Label FROM dbo.ReferenceTables WHERE Active=1 ORDER BY NameAr")), d.ReferenceTableId);
        var rule = Choices(LookupChoices(db.Query("SELECT Id,Label FROM dbo.GenderRules WHERE Active=1 ORDER BY Label")), d.GenderRuleId);
        var def = Ui.Input(d.DefaultText);
        var linkedFields = (pending ?? (templateId.HasValue ? DynamicVariables.Load(db, templateId.Value) : DynamicVariables.Library(db))).Where(x => !x.Token.Equals(d.Token, StringComparison.OrdinalIgnoreCase)).ToList();
        var linkedOptions = new List<Choice> { new(null, "— اختر الحقل —") };
        linkedOptions.AddRange(linkedFields.Select(x => new Choice(x.Token, x.Label)));
        var link = Choices(linkedOptions, d.LinkedToken);
        var expression = Ui.Input(d.Expression, true);
        var options = Ui.Input(d.Options,true);
        options.ToolTip="للصورة: العرض × الارتفاع بالملم مثل 35x45؛ للقائمة: الخيارات";
        options.AcceptsReturn = true;
        options.Height = 80;
        var male = Ui.Input(d.MaleText);
        var female = Ui.Input(d.FemaleText);
        var order = Ui.Input(d.SortOrder.ToString(), true);
        var required = new CheckBox { Content = "إجباري", IsChecked = d.Required, Margin = new Thickness(8) };
        var fields = new System.Windows.Controls.Primitives.UniformGrid { Columns = 2 };
        foreach (var (text, control) in new (string, UIElement)[] { ("عنوان الإدخال", label), ("نوع البيانات", type), ("اللغة", language), ("مصدر القيمة", source), ("الجدول المرجعي للقائمة", reference), ("قاعدة اللغة", rule), ("القيمة الافتراضية", def), ("الحقل المرتبط", link), ("صيغة الحساب أو الشرط", expression), ("صيغة المذكر الخاصة بالقالب", male), ("صيغة المؤنث الخاصة بالقالب", female), ("ترتيب الحقل", order), ("الحقل إلزامي", required) })
        {
            var f = new StackPanel { Margin = new Thickness(7) };
            Ui.Label(f, text, control);
            fields.Children.Add(f);
        }
        p.Children.Add(fields);
        Ui.Label(p, "خيارات القائمة (كل خيار في سطر) / أبعاد الصورة بالملم 35x45", options);
        var fieldChoice = Choices(linkedOptions);
        var calcTools = new WrapPanel();
        calcTools.Children.Add(fieldChoice);
        calcTools.Children.Add(Ui.Button("إضافة الحقل للحساب", () => { if (fieldChoice.SelectedValue is string key) { expression.Text = expression.Text.Insert(expression.CaretIndex, "[" + key + "]"); } }));
        p.Children.Add(calcTools);
        p.Children.Add(Ui.Text("حساب: [GPA] + [Bonus] أو ([A]+[B])/2\nشرط: اختر المتغير المرتبط واكتب القيمة المتوقعة|النص إذا تحقق|النص إذا لم يتحقق\nالصورة: مصدر يدوي أو صورة الطالب. التوقيع يدوي بعد الطباعة. القيم المحسوبة لا تُدخل يدوياً."));
        if (templateId == null)
        {
            male.IsEnabled = female.IsEnabled = order.IsEnabled = false;
        }
        Definition? result = null;
        Ui.SetDialog(w, p, "حفظ", () =>
        {
            if (!int.TryParse(order.Text, out int sort))
                throw new ArgumentException("ترتيب غير صالح.");
            string src = Db.Str(source.SelectedValue), dt = Db.Str(type.SelectedValue);
            if (templateId == null && src == "gender" && rule.SelectedValue == null)
                throw new ArgumentException("في مكتبة المتغيرات اختر قاعدة لغوية مركزية.");
            var updated = d with
            {
                VariableId = templateId.HasValue ? null : d.VariableId,
                Label = label.Text.Trim(),
                DataType = dt,
                Language = Db.Str(language.SelectedValue),
                SourceKey = src,
                DefaultText = def.Text,
                ReferenceTableId = reference.SelectedValue as int?,
                GenderRuleId = rule.SelectedValue as int?,
                LinkedToken = Db.Str(link.SelectedValue),
                Expression = expression.Text.Trim(),
                Options = options.Text,
                MaleText = male.Text,
                FemaleText = female.Text,
                Required = required.IsChecked == true,
                SortOrder = sort
            };
            DynamicVariables.Validate(updated);
            result = updated;
        });
        return w.ShowDialog() == true ? result : null;
    }
}
