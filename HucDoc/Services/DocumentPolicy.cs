namespace HucDoc;

// Shared UI/service policies. Stored historical content is never rewritten.
public static class DocumentPolicy
{
    public const string ManualSignature = "signature.manual";
    public static bool HandDate(string source,string token)=>source.Equals("signature.date.manual",StringComparison.OrdinalIgnoreCase) || (SignerDirectory.Slot(source)>=0&&SignerDirectory.Key(source).Equals("SignatureDate",StringComparison.OrdinalIgnoreCase)) || new[]{"SignatureDate","SigningDate","SignerDate","SignerSignatureDate"}.Contains(token.Replace("_","").Replace(".","").Replace("-",""),StringComparer.OrdinalIgnoreCase);
    public static bool HandSignature(string source, string token)
    {
        if(HandDate(source,token)||source.Equals(ManualSignature,StringComparison.OrdinalIgnoreCase) || source.Equals("signature.date.manual",StringComparison.OrdinalIgnoreCase) ||
           (SignerDirectory.Slot(source)>=0 && SignerDirectory.Key(source).Equals("Signature",StringComparison.OrdinalIgnoreCase))) return true;
        var key=token.Replace("_","").Replace(".","").Replace("-","");
        return key.Equals("Signature",StringComparison.OrdinalIgnoreCase) ||
            new[]{"Signature1","Signature2","Signature3","SignerSignature","Signer2Signature","Signer3Signature"}.Contains(key,StringComparer.OrdinalIgnoreCase);
    }
    public static bool AllowsPerson(string scope,bool isGraduate)=>scope switch
    {
        "All"=>true,"Students"=>!isGraduate,"Graduates"=>isGraduate,_=>false
    };
    public static string ScopeLabel(string scope)=>scope switch
    {
        "Students"=>"الطلبة فقط","Graduates"=>"الخريجون فقط",_=>"الطلبة والخريجون"
    };
}
