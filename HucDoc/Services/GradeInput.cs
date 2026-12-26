using System.Globalization;
namespace HucDoc;
public static class GradeInput
{
    public static decimal? Parse(string text)
    {
        text=text.Trim();
        if(text.Length==0)return null;
        text=new string(text.Select(c=>c is >= '٠' and <= '٩' ? (char)('0'+c-'٠') : c is >= '۰' and <= '۹' ? (char)('0'+c-'۰') : c is '٫' or ',' ? '.' : c).ToArray());
        if(!decimal.TryParse(text,NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out var v)||v<0||v>100||decimal.Round(v,2)!=v)
            throw new ArgumentException("الدرجة من 0 إلى 100 وبحد أقصى منزلتان عشريتان.");
        return v;
    }
    public static string Format(decimal? v)=>v?.ToString("0.##",CultureInfo.InvariantCulture)??"";
    public static int Sort(string s)=>int.TryParse(s,out var n)?n:int.MaxValue;
}
