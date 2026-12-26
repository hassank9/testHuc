using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using System.Data;
using System.Globalization;
namespace HucDoc.ViewModels;
public abstract class Observable : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;
    protected bool Set<T>(ref T variable, T value, [CallerMemberName] string name = "")
    {
        if (EqualityComparer<T>.Default.Equals(variable, value))
            return false;
        variable = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        return true;
    }
    protected void Notify([CallerMemberName] string name = "") => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
public sealed class RelayCommand : ICommand
{
    readonly Action action; readonly Func<bool>? can;
    public RelayCommand(Action action, Func<bool>? can = null)
    {
        this.action = action;
        this.can = can;
    }
    public event EventHandler? CanExecuteChanged { add { CommandManager.RequerySuggested += value; } remove { CommandManager.RequerySuggested -= value; } }
    public bool CanExecute(object? parameter) => can?.Invoke() ?? true;
    public void Execute(object? parameter) => Ui.Run(action);
}
public sealed class ShellViewModel : Observable
{
    string title = "", subtitle = "", status = "", selected = "";
    public string Title
    {
        get => title; set => Set(ref title, value);
    }
    public string Subtitle
    {
        get => subtitle; set => Set(ref subtitle, value);
    }
    public string Status
    {
        get => status; set => Set(ref status, value);
    }
    public string Selected
    {
        get => selected; set => Set(ref selected, value);
    }
}
public sealed class GridViewModel : Observable
{
    readonly DataTable original; string search = ""; DataView rows; public GridViewModel(DataTable data)
    {
        original = data;
        rows = data.DefaultView;
    }
    public string Search
    {
        get => search; set
        {
            if (Set(ref search, value)) Apply();
        }
    }
    readonly Dictionary<string,string> filters=new();
    public void Filter(string column,string? value)
    {
        if(value==null) filters.Remove(column); else filters[column]=value;
        Apply();
    }
    void Apply()
    {
        var q=search.Trim();
        if(q=="" && filters.Count==0) Rows=original.DefaultView;
        else {
            var t=original.Clone();
            foreach(DataRow r in original.Rows)
                if(filters.All(f=>Db.Str(r[f.Key])==f.Value) && (q=="" || original.Columns.Cast<DataColumn>().Any(c=>c.DataType!=typeof(byte[]) && Db.Str(r[c]).Contains(q,StringComparison.CurrentCultureIgnoreCase)))) t.ImportRow(r);
            Rows=t.DefaultView;
        }
        Notify(nameof(Count));
    }
    public DataView Rows
    {
        get => rows; private set => Set(ref rows, value);
    }
    public int Count => Rows.Count;
}
public sealed class FieldValueViewModel : Observable
{
    string value = ""; public string Token
    {
        get;
    }
    public FieldValueViewModel(string token, string initial)
    {
        Token = token;
        value = initial;
    }
    public string Value
    {
        get => value; set => Set(ref this.value, value);
    }
}
