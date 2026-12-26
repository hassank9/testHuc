namespace HucDoc;

public sealed record SignerRecord(int Id,string NameAr,string NameEn,string TitleAr,string TitleEn,string AcademicTitleAr,string AcademicTitleEn,byte[]? Signature)
{
    public static string Combine(string name,string title) => string.Join("\n",new[]{name,title}.Where(s=>!string.IsNullOrWhiteSpace(s)));
    public string Value(string key)=>key switch {
        "NameAr"=>NameAr,"NameEn"=>NameEn,"TitleAr"=>TitleAr,"TitleEn"=>TitleEn,
        "AcademicTitleAr"=>AcademicTitleAr,"AcademicTitleEn"=>AcademicTitleEn,
        "NameAndTitleAr"=>Combine(NameAr,TitleAr),"NameAndTitleEn"=>Combine(NameEn,TitleEn),_=>""
    };
    public static readonly string[] TextKeys={"NameAr","NameEn","TitleAr","TitleEn","AcademicTitleAr","AcademicTitleEn","NameAndTitleAr","NameAndTitleEn"};
}
public static partial class SignerDirectory
{
    static readonly string[] prefixes={"signer.","signer2.","signer3."};
    public static int Slot(string source)=>Array.FindIndex(prefixes,p=>source.StartsWith(p,StringComparison.OrdinalIgnoreCase));
    public static string Prefix(int slot)=>prefixes[slot];
    public static string Key(string source)=>source[(source.IndexOf('.')+1)..];
    public static void Apply(Dictionary<string,string> values,int slot,SignerRecord? record)
    {
        foreach(string key in SignerRecord.TextKeys)values[Prefix(slot)+key]=record?.Value(key)??"";
    }
}
