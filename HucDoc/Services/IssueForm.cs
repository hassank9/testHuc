using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using Microsoft.Win32;
using HucDoc.ViewModels;
namespace HucDoc;
public sealed class IssueForm
{
    public FrameworkElement View
    {
        get;
    }
    readonly Db db; readonly List<Definition> fields; readonly Dictionary<string, Func<string>> readers = new(StringComparer.OrdinalIgnoreCase); readonly Dictionary<string, FieldValueViewModel> viewModels = new(StringComparer.OrdinalIgnoreCase); public Dictionary<string, byte[]> Images
    {
        get;
    }
    public IssueForm(Db db, List<Definition> definitions, Dictionary<string, string> sources, Dictionary<string, byte[]> images, Dictionary<string,string>? saved=null,bool autoOnly=false,SignerSelection? signerSelection=null,bool readOnly=false)
    {
        this.db = db;
        fields = definitions;
        Images = images;
        var grid = new System.Windows.Controls.Primitives.UniformGrid { Columns = 2 };
        foreach (var d in fields)
        {
            var p = new StackPanel { Margin = new Thickness(8) };
            if(readOnly){
                p.Children.Add(Ui.Text(d.Label,14,true));
                var value=saved?.GetValueOrDefault(d.Token)??"";
                if(DocumentPolicy.HandSignature(d.SourceKey,d.Token))p.Children.Add(Ui.Text("التوقيع اليدوي بعد الطباعة"));
                else if(d.DataType=="image"&&Images.TryGetValue(d.Token,out var picture)){
                    try{p.Children.Add(new Image{Source=PhotoEditor.Decode(picture),Height=120,Stretch=System.Windows.Media.Stretch.Uniform});}
                    catch{p.Children.Add(Ui.Text("تعذر عرض الصورة المحفوظة."));}
                }else{var box=Ui.Input(value,d.Language=="en"||d.DataType=="number");box.IsReadOnly=true;box.AcceptsReturn=true;box.TextWrapping=TextWrapping.Wrap;p.Children.Add(box);}
                readers[d.Token]=()=>value;grid.Children.Add(p);continue;
            }
            if(DocumentPolicy.HandSignature(d.SourceKey,d.Token)){Images.Remove(d.Token);readers[d.Token]=()=>"";p.Children.Add(Ui.Text(d.Label,14,true));p.Children.Add(Ui.Text("يُستكمل يدوياً بعد الطباعة."));grid.Children.Add(p);continue;}
            var initial = saved!=null && saved.TryGetValue(d.Token,out var previous) ? previous : DynamicVariables.Initial(db, d, sources);
            var friendly = d.Label.Equals(d.Token, StringComparison.OrdinalIgnoreCase) ? Documents.SourceChoices().FirstOrDefault(x => Equals(x.Value, d.SourceKey))?.Label ?? d.Label : d.Label;
            p.Children.Add(Ui.Text(friendly + (d.Required ? " *" : ""), 14, true));
            // A missing graduation order may always be completed for this document.
            bool orderField = d.SourceKey is "student.OrderNo" or "student.OrderDate" or "order.Graduation.No" or "order.Graduation.Date";
            bool orderMissing = orderField && string.IsNullOrWhiteSpace(sources.GetValueOrDefault(d.SourceKey));
            bool readOnlyAuto = autoOnly && !orderMissing;
            var vm = new FieldValueViewModel(d.Token, initial);
            viewModels[d.Token] = vm;
            bool computed = d.SourceKey is "linked" or "system.DocumentNo" or "system.IssueDate" || d.DataType is "calculated" or "conditional";
            int signerSlot=SignerDirectory.Slot(d.SourceKey);
            bool picker=signerSelection!=null && signerSlot>=0;
            if(picker)
            {
                var state=signerSelection!;
                var choice=new ComboBox {DisplayMemberPath="Label",SelectedValuePath="Value",MinHeight=44,IsTextSearchEnabled=true,MaxDropDownHeight=350};
                var itemStyle=new Style(typeof(ComboBoxItem));
                itemStyle.Setters.Add(new Setter(FrameworkElement.MinHeightProperty,40d));
                itemStyle.Setters.Add(new Setter(Control.PaddingProperty,new Thickness(8)));
                choice.ItemContainerStyle=itemStyle;
                bool refreshing=false;
                void RefreshChoices()
                {
                    refreshing=true;
                    try
                    {
                        var options=state.Options();
                        if(state.Ids[signerSlot] is int selected && options.All(x=>!Equals(x.Value,selected)))
                            options.Add(new(selected,"المسؤول المحفوظ (غير متاح الآن)"));
                        choice.ItemsSource=options;choice.SelectedValue=state.Ids[signerSlot];
                        if(choice.SelectedIndex<0)choice.SelectedIndex=0;
                    }
                    finally {refreshing=false;}
                }
                RefreshChoices();
                choice.DropDownOpened+=(_,_)=>Ui.Run(RefreshChoices);
                choice.SelectionChanged+=(_,_)=>{
                    if(refreshing)return;
                    try {state.Select(signerSlot,choice.SelectedValue as int?);}
                    catch(Exception ex){Ui.Error(ex);RefreshChoices();}
                };
                p.Children.Add(choice);
                // Synchronize all fields of the same slot and leave other fields untouched.
                state.Changed+=(slot,_)=>{if(slot==signerSlot){refreshing=true;try{choice.SelectedValue=state.Ids[slot];if(choice.SelectedIndex<0)RefreshChoices();}finally{refreshing=false;}}};
            }
            if (d.DataType == "image")
            {
                var status=Ui.Text("");
                var thumbnail=new Image{Height=130,Stretch=System.Windows.Media.Stretch.Uniform};
                void RefreshPhoto(){var has=Images.TryGetValue(d.Token,out var bytes);thumbnail.Source=has?PhotoEditor.Decode(bytes!):null;status.Text=has?"صورة جاهزة":"لم تُحدد صورة";}
                if (!autoOnly && d.SourceKey is ("manual" or "student.Photo"))
                {
                    var row = new WrapPanel();
                    void SelectPhoto(bool scan){var f=Files5.Pick(true,scan);if(f.HasValue){Images[d.Token]=f.Value.Bytes;RefreshPhoto();}}
                    row.Children.Add(Ui.Button("اختيار",()=>SelectPhoto(false)));
                    row.Children.Add(Ui.Button("مسح",()=>SelectPhoto(true)));
                    row.Children.Add(Ui.Button("قص وتدوير",()=>{if(!Images.TryGetValue(d.Token,out var bytes))throw new ArgumentException("اختر الصورة.");var edited=PhotoEditor.Edit(bytes);if(edited!=null){Images[d.Token]=edited;RefreshPhoto();}}));
                    row.Children.Add(Ui.Button("إزالة",()=>{Images.Remove(d.Token);RefreshPhoto();}));
                    p.Children.Add(row);
                }
                p.Children.Add(thumbnail);p.Children.Add(status);RefreshPhoto();
                readers[d.Token] = () => "";
            }
            else if(picker)
            {
                var box=Ui.Input(initial,d.SourceKey.EndsWith("En",StringComparison.Ordinal));
                box.AcceptsReturn=true;if(d.SourceKey.Contains(".NameAndTitle"))box.MinHeight=64;box.TextWrapping=TextWrapping.Wrap;box.IsReadOnly=true;
                box.SetBinding(TextBox.TextProperty,new Binding(nameof(FieldValueViewModel.Value)){Source=vm,UpdateSourceTrigger=UpdateSourceTrigger.PropertyChanged});
                p.Children.Add(box);
                signerSelection!.Changed+=(slot,record)=>{if(slot==signerSlot)vm.Value=record?.Value(SignerDirectory.Key(d.SourceKey))??"";};
                readers[d.Token]=()=>vm.Value.Trim();
            }
            else if (!computed && d.DataType == "date")
            {
                var date = new DatePicker{IsEnabled=!readOnlyAuto};
                if (DateTime.TryParse(initial, out var value))
                    date.SelectedDate = value;
                p.Children.Add(date);
                readers[d.Token] = () => date.SelectedDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "";
            }
            else if (!computed && d.DataType == "choice")
            {
                var items = DynamicVariables.Options(db, d).ToList();
                items.Insert(0, "");
                if (initial != "" && !items.Contains(initial))
                    items.Add(initial);
                var choice = new ComboBox { ItemsSource = items, SelectedItem = initial, IsEnabled=!readOnlyAuto };
                if (choice.SelectedIndex < 0)
                    choice.SelectedIndex = 0;
                p.Children.Add(choice);
                readers[d.Token] = () => Db.Str(choice.SelectedItem);
            }
            else if (!computed && d.DataType == "multiple")
            {
                var items = DynamicVariables.Options(db, d).ToList();
                foreach(var v in initial.Split(';',StringSplitOptions.TrimEntries|StringSplitOptions.RemoveEmptyEntries))if(!items.Contains(v))items.Add(v);
                var box = new ListBox { ItemsSource = items, SelectionMode = SelectionMode.Multiple, Height = 100,IsEnabled=!readOnlyAuto };
                foreach (var v in initial.Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
                    if (items.Contains(v))
                        box.SelectedItems.Add(v);
                p.Children.Add(box);
                readers[d.Token] = () => string.Join("; ", box.SelectedItems.Cast<string>());
            }
            else
            {
                var box = Ui.Input(initial, d.Language == "en" || d.DataType == "number");
                box.SetBinding(TextBox.TextProperty, new Binding(nameof(FieldValueViewModel.Value)) { Source = vm, UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged });
                box.IsReadOnly = computed || readOnlyAuto;
                p.Children.Add(box);
                readers[d.Token] = () => vm.Value.Trim();
            }
            p.Children.Add(new TextBlock { Text = picker ? "اختر المخول — تُحدّث حقول اسمه ومنصبه معاً" : orderMissing ? "غير مسجل — يمكن إدخاله لهذه الوثيقة فقط" : d.SourceKey == "manual" ? "إدخال يدوي" : initial.Length == 0 && d.Required && !computed && d.DataType != "image" ? "ناقص — أكمل القيمة" : computed ? "يحتسب تلقائياً" : initial.Length > 0 ? "معبأ تلقائياً • قابل للتعديل" : "يمكن استكماله يدوياً", FontSize = 11, Foreground = initial.Length == 0 && d.Required && !computed && d.DataType != "image" ? System.Windows.Media.Brushes.DarkOrange : System.Windows.Media.Brushes.SlateGray, Margin = new Thickness(0, 0, 0, 5) });
            grid.Children.Add(p);
        }
        View = grid;
    }
    public Dictionary<string, string> Read() => readers.ToDictionary(x => x.Key, x => x.Value(), StringComparer.OrdinalIgnoreCase);
    public void ShowResults(Dictionary<string, string> values)
    {
        foreach (var d in fields.Where(d => d.SourceKey is "linked" or "system.DocumentNo" or "system.IssueDate" || d.DataType is "calculated" or "conditional"))
            if (viewModels.TryGetValue(d.Token, out var vm))
                vm.Value = values.GetValueOrDefault(d.Token) ?? "";
    }
}
