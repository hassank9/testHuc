using System.Runtime.InteropServices;
namespace HucDoc;

// All Office automation takes place on the workstation, not the SQL Server.
internal static class ExcelOffice
{
    static void WithBook(string path,Action<dynamic,dynamic> run)
    {
        var type=Type.GetTypeFromProgID("Excel.Application")??throw new InvalidOperationException("Microsoft Excel غير مثبت على هذا الجهاز.");
        dynamic? app=null,book=null;
        try{app=Activator.CreateInstance(type)!;app.Visible=false;app.DisplayAlerts=false;app.AutomationSecurity=3;book=app.Workbooks.Open(path,UpdateLinks:0,ReadOnly:true,AddToMru:false);app.CalculateFull();run(app,book);}
        finally{try{if(book!=null){try{book.Close(false);}finally{Marshal.FinalReleaseComObject(book);}}}finally{if(app!=null){try{app.Quit();}finally{Marshal.FinalReleaseComObject(app);}}}}
    }
    public static void Export(string file,string target,bool xps)=>WithBook(file,(app,book)=>book.ExportAsFixedFormat(xps?1:0,target,0,true,false));
    public static void Print(string file)=>WithBook(file,(app,book)=>{app.Visible=true;book.Activate();if(!(bool)app.Dialogs[8].Show())throw new OperationCanceledException("ألغيت الطباعة.");});
}
