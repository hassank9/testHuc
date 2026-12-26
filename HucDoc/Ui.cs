using System.Data;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;

namespace HucDoc;
public static class Ui
{
    public static void Error(Exception ex) => MessageBox.Show(ex.GetBaseException().Message, "HucDoc", MessageBoxButton.OK, MessageBoxImage.Error, MessageBoxResult.OK, MessageBoxOptions.RtlReading | MessageBoxOptions.RightAlign);
    public static void Info(string message) => MessageBox.Show(message, "HucDoc", MessageBoxButton.OK, MessageBoxImage.Information);
    public static bool Confirm(string text) => MessageBox.Show(text, "تأكيد", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;
    public static void Run(Action a)
    {
        try
        {
            a();
        }
        catch (Exception ex) { Error(ex); }
    }
    public static TextBlock Text(string value, double size = 14, bool bold = false) => new() { Text = value, FontSize = size, FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Left, Margin = new Thickness(0, 3, 0, 5) };
    public static Button Button(string title, Action run, bool primary = false)
    {
        var b = new Button { Content = title };
        if (primary)
            b.Style = (Style)Application.Current.FindResource("Primary");
        b.Command = new ViewModels.RelayCommand(run);
        return b;
    }
    public static Border Card(UIElement child) => new() { Child = child, Background = Brushes.White, CornerRadius = new CornerRadius(12), BorderBrush = new SolidColorBrush(Color.FromRgb(225,225,229)), BorderThickness = new Thickness(1), Padding = new Thickness(20), Margin = new Thickness(0, 0, 0, 12) };
    public static TextBox Input(string value = "", bool ltr = false) => new() { Text = value, MinWidth = 160, FlowDirection = ltr ? FlowDirection.LeftToRight : FlowDirection.RightToLeft, TextAlignment = TextAlignment.Left };
    public static void Label(Panel p, string label, UIElement control)
    {
        p.Children.Add(Text(label, 13, true));
        p.Children.Add(control);
    }
    public static StackPanel Row() => new() { Orientation = Orientation.Horizontal };
    public static void FitWindow(Window w, double width, double height)
    {
        var area = SystemParameters.WorkArea;
        double maxW = Math.Max(280, area.Width - 24);
        double maxH = Math.Max(220, area.Height - 24);
        w.MaxWidth = maxW;
        w.MaxHeight = maxH;
        w.MinWidth = Math.Min(440, maxW);
        w.MinHeight = Math.Min(340, maxH);
        w.Width = Math.Min(Math.Max(w.MinWidth, width), maxW);
        w.Height = Math.Min(Math.Max(w.MinHeight, height), maxH);
        w.ResizeMode = ResizeMode.CanResize;
    }
    public static Window Dialog(string title, double width = 680, double height = 720)
    {
        var w = new Window { Title = title, FlowDirection = FlowDirection.RightToLeft, WindowStartupLocation = WindowStartupLocation.CenterOwner };
        FitWindow(w, width, height);
        var owner = Application.Current.Windows.OfType<Window>().FirstOrDefault(x => x.IsActive);
        if (owner != null && owner.IsVisible)
            w.Owner = owner;
        else
            w.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        return w;
    }
    public static ScrollViewer Scroll(UIElement body) => new()
    {
        Content = body, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
        HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
        CanContentScroll = false, PanningMode = PanningMode.VerticalOnly,
        HorizontalContentAlignment = HorizontalAlignment.Stretch,
        VerticalContentAlignment = VerticalAlignment.Top
    };
    public static void SetDialog(Window w, UIElement body, string label, Action save)
    {
        // Keep the form viewport in a star-sized row; the footer cannot consume it.
        w.Height = Math.Min(w.MaxHeight, Math.Max(w.Height, 430));
        var grid = new Grid { Margin = new Thickness(14) };
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        var title = Text(w.Title, 18, true);
        title.Margin = new Thickness(5, 2, 5, 10);
        grid.Children.Add(title);
        var frame = new Border
        {
            Background = Brushes.White, BorderBrush = new SolidColorBrush(Color.FromRgb(225,225,229)),
            BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10),
            Padding = new Thickness(12),
            Child = body is TabControl ? body : Scroll(body)
        };
        System.Windows.Controls.Grid.SetRow(frame, 1);
        grid.Children.Add(frame);
        var buttons = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
        var saveButton = Button(label, () => { save(); w.DialogResult = true; }, true);
        saveButton.IsDefault = true;
        buttons.Children.Add(saveButton);
        var cancel = Button("إلغاء", () => w.DialogResult = false);
        cancel.IsCancel = true;
        buttons.Children.Add(cancel);
        System.Windows.Controls.Grid.SetRow(buttons, 2);
        grid.Children.Add(buttons);
        w.Content = grid;
    }
    public static DataGrid Grid(DataTable t, params (string Key, string Label)[] columns)
    {
        var g = new DataGrid { FlowDirection = FlowDirection.RightToLeft, ItemsSource = t.DefaultView, Margin = new Thickness(0, 10, 0, 0) };
        foreach (var (key, label) in columns)
        {
            if (!t.Columns.Contains(key))
                continue;
            var binding = new Binding("[" + key + "]") { StringFormat = t.Columns[key]!.DataType == typeof(DateTime) ? "yyyy-MM-dd" : null };
            if (t.Columns[key]!.DataType == typeof(bool))
                binding.Converter = new ArabicBoolConverter();
            var style = new Style(typeof(TextBlock));
            bool ltr = label.Contains("English") || key.EndsWith("En") || key is "Code" or "Token" or "StudentNo" or "DocumentNo";
            style.Setters.Add(new Setter(FrameworkElement.FlowDirectionProperty, ltr ? FlowDirection.LeftToRight : FlowDirection.RightToLeft));
            style.Setters.Add(new Setter(TextBlock.TextAlignmentProperty, TextAlignment.Left));
            style.Setters.Add(new Setter(FrameworkElement.MarginProperty, new Thickness(10,0,8,0)));
            style.Setters.Add(new Setter(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center));
            style.Setters.Add(new Setter(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis));
            g.Columns.Add(new DataGridTextColumn { Header = label, Binding = binding, ElementStyle = style, Width = new DataGridLength(1, DataGridLengthUnitType.Star), MinWidth = 75 });
        }
        return g;
    }
    public static void Filter(DataGrid grid, DataTable source, string term)
    {
        var q = term.Trim();
        if (q == "")
        {
            grid.ItemsSource = source.DefaultView;
            return;
        }
        var result = source.Clone();
        foreach (DataRow row in source.Rows)
            if (source.Columns.Cast<DataColumn>().Any(c => c.DataType != typeof(byte[]) && Db.Str(row[c]).Contains(q, StringComparison.CurrentCultureIgnoreCase)))
                result.ImportRow(row);
        grid.ItemsSource = result.DefaultView;
    }
    public static DataRowView Selected(DataGrid g) => g.SelectedItem as DataRowView ?? throw new InvalidOperationException("اختر سجلاً أولاً.");
    public static string Prompt(string title, string label, string initial = "")
    {
        var w = Dialog(title, 520, 270);
        var p = new StackPanel();
        var box = Input(initial);
        Label(p, label, box);
        SetDialog(w, p, "موافق", () => { });
        return w.ShowDialog() == true ? box.Text.Trim() : "";
    }
}

public sealed class ArabicBoolConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => value is bool b ? (b ? "نعم" : "لا") : "—";
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => Binding.DoNothing;
}
