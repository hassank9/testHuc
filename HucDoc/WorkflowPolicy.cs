namespace HucDoc;
// Pure transition policy; shared by the actual WPF client and cross-platform tests.
public static class WorkflowPolicy
{
    public static string Label(string state)=>state switch{"Draft"=>"مسودة","Preparing"=>"قيد الإعداد","Review"=>"قيد التدقيق","Reviewed"=>"مدققة بانتظار الاعتماد","Returned"=>"معادة للتعديل","Rejected"=>"مرفوضة","Cancelled"=>"ملغاة","Issued"=>"صادرة",_=>state};
    public static string Group(string state)=>state switch
    {
        "Draft" or "Preparing" or "Returned"=>"work",
        "Review" or "Reviewed"=>"review",
        "Issued"=>"issued",
        "Rejected" or "Cancelled"=>"closed",
        _=>"other"
    };
    public static bool CanSee(bool owner,bool review,bool approve)=>owner||review||approve;
    public static bool CanPreview(bool canSee,string state,bool archiveView)=>canSee&&(state!="Issued"||archiveView);
    public static bool CanDirectIssue(bool create,bool owner,string state,bool requiresReview)=>CanEdit(create,owner,state)&&!requiresReview;
    public static bool CanApprove(bool approve,string state)=>approve&&state=="Reviewed";
    public static bool CanEdit(bool create,bool owner,string state)=>create&&owner&&state is ("Draft" or "Preparing" or "Returned");
    public static bool Allows(bool create,bool review,bool approve,bool owner,string state,string next)=>next switch
    {
        "Preparing" or "Review"=>CanEdit(create,owner,state),
        "Reviewed"=>state=="Review"&&review,
        "Returned" or "Rejected"=>(state=="Review"&&review)||(state=="Reviewed"&&approve),
        "Cancelled"=>CanEdit(create,owner,state)||((state=="Review"||state=="Reviewed")&&approve),
        _=>false
    };
}
