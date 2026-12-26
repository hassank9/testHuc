using System.Data;

namespace HucDoc;

public static partial class SignerDirectory
{
    const string SelectColumns=@"SELECT s.Id,s.NameAr,s.NameEn,COALESCE(NULLIF(p.NameAr,N''),s.TitleAr) TitleAr,COALESCE(NULLIF(p.NameEn,N''),s.TitleEn) TitleEn,a.NameAr AcademicTitleAr,a.NameEn AcademicTitleEn";
    const string From=@" FROM dbo.Signatories s LEFT JOIN dbo.ReferenceValues p ON p.Id=s.PositionId LEFT JOIN dbo.ReferenceValues a ON a.Id=s.AcademicTitleId";
    const string Eligible=@" WHERE s.Active=1 AND(s.EffectiveFrom IS NULL OR s.EffectiveFrom<=@d) AND(s.EffectiveTo IS NULL OR s.EffectiveTo>=@d)";
    public static SignerRecord? Get(Db db,int? id,DateTime date)
    {
        if(id==null)return null;
        var t=db.Query(SelectColumns+From+Eligible+" AND s.Id=@i",("@d",date.Date),("@i",id));
        if(t.Rows.Count!=1)throw new InvalidOperationException("المخول غير نشط أو خارج فترة التكليف.");
        var r=t.Rows[0];return new((int)r["Id"],Db.Str(r["NameAr"]),Db.Str(r["NameEn"]),Db.Str(r["TitleAr"]),Db.Str(r["TitleEn"]),Db.Str(r["AcademicTitleAr"]),Db.Str(r["AcademicTitleEn"]),null);
    }
    public static List<Choice> Choices(Db db,DateTime date)
    {
        var choices=new List<Choice>{new(null,"— اختر المسؤول —")};
        foreach(DataRow r in db.Query(SelectColumns+From+Eligible+" ORDER BY s.NameAr,s.Id",("@d",date.Date)).Rows)
            choices.Add(new(r["Id"],string.Join(" • ",new[]{Db.Str(r["NameAr"]),Db.Str(r["TitleAr"]),Db.Str(r["NameEn"])}.Where(x=>x!=""))));
        return choices;
    }

}
/// <summary>Selection state is local to one document, not the centrally stored signatory.</summary>
public sealed class SignerSelection
{
    readonly Db db;readonly Func<DateTime> date;
    public int?[] Ids {get;}
    public event Action<int,SignerRecord?>? Changed;
    public SignerSelection(Db db,Func<DateTime> date,int?[]? ids=null)
    {
        this.db=db;this.date=date;
        Ids=new int?[3];if(ids!=null)Array.Copy(ids,Ids,Math.Min(ids.Length,3));
    }
    public List<Choice> Options()=>SignerDirectory.Choices(db,date());
    public void Select(int slot,int? id)
    {
        var record=SignerDirectory.Get(db,id,date());
        Ids[slot]=id; Changed?.Invoke(slot,record);
    }
    public void Validate() {foreach(var id in Ids.Where(i=>i!=null))SignerDirectory.Get(db,id,date());}
}
