using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Xps.Packaging;

namespace HucDoc;

public partial class MainWindow
{
    // Render a temporary copy with Word on the employee's computer. Never update archived bytes.
    void DocumentPreviewWindow(byte[] bytes,string name,string subtitle,string? warning=null,Action? pdf=null)
    {
        var office=ExcelTemplateEngine.AppLabel(bytes);var ext=ExcelTemplateEngine.Extension(bytes);
        var win=Ui.Dialog("معاينة الوثيقة",1100,850);
        var root=new DockPanel{Margin=new Thickness(14)};
        var top=new StackPanel();
        top.Children.Add(Ui.Text(subtitle,20,true));
        if(warning!=null)top.Children.Add(Ui.Text(warning,14,true));
        var status=Ui.Text("جارٍ إعداد المعاينة بواسطة Microsoft Office…",13);top.Children.Add(status);
        DockPanel.SetDock(top,Dock.Top);root.Children.Add(top);
        var actions=new WrapPanel();
        actions.Children.Add(Ui.Button("فتح نسخة مؤقتة في "+office,()=>OpenWordCopy(bytes,name)));
        if(pdf!=null)actions.Children.Add(Ui.Button("فتح PDF المحفوظ",pdf));
        actions.Children.Add(Ui.Button("إغلاق",win.Close,true));
        DockPanel.SetDock(actions,Dock.Bottom);root.Children.Add(actions);
        var viewer=new DocumentViewer{FlowDirection=FlowDirection.LeftToRight,Visibility=Visibility.Collapsed};
        viewer.CommandBindings.Add(new CommandBinding(ApplicationCommands.Print,(_,e)=>e.Handled=true,(_,e)=>{e.CanExecute=false;e.Handled=true;}));
        root.Children.Add(viewer);win.Content=root;
        string dir=Path.Combine(Path.GetTempPath(),"HucDoc_preview_"+Guid.NewGuid().ToString("N"));
        string docPath=Path.Combine(dir,"document"+ext),xpsPath=Path.Combine(dir,"document.xps");
        XpsDocument? xps=null;int finished=0,closed=0;
        void Cleanup(){try{Directory.Delete(dir,true);}catch{}}
        win.Closed+=(_,_)=>{Interlocked.Exchange(ref closed,1);viewer.Document=null;xps?.Close();if(Volatile.Read(ref finished)==1)Cleanup();};
        win.Loaded+=(_,_)=>
        {
            var worker=new Thread(()=>
            {
                string? error=null;
                try{Directory.CreateDirectory(dir);File.WriteAllBytes(docPath,bytes);if(ext==".xlsx")ExcelOffice.Export(docPath,xpsPath,true);else WordXps(docPath,xpsPath);}
                catch(Exception ex){error=ex.GetBaseException().Message;}
                Interlocked.Exchange(ref finished,1);
                if(Volatile.Read(ref closed)==1){Cleanup();return;}
                try{win.Dispatcher.BeginInvoke(new Action(()=>
                {
                    if(Volatile.Read(ref closed)==1){Cleanup();return;}
                    if(error!=null){status.Text="تعذرت المعاينة المدمجة. افتح النسخة المؤقتة أو PDF المحفوظ. "+error;return;}
                    try{xps=new XpsDocument(xpsPath,FileAccess.Read);viewer.Document=xps.GetFixedDocumentSequence();viewer.Visibility=Visibility.Visible;status.Text="معاينة الصفحات • استخدم أدوات التكبير والتنقل.";}
                    catch(Exception ex){status.Text="تعذر فتح عرض الصفحات. افتح الملف المؤقت. "+ex.GetBaseException().Message;}
                }));}catch{Cleanup();}
            });
            worker.SetApartmentState(ApartmentState.STA);worker.IsBackground=true;worker.Start();
        };
        win.ShowDialog();
    }
    static void WordXps(string docx,string xps)
    {
        var type=Type.GetTypeFromProgID("Word.Application")??throw new InvalidOperationException("Microsoft Word غير مثبت على هذا الجهاز.");
        dynamic? app=null,doc=null;
        try
        {
            app=Activator.CreateInstance(type)!;app.Visible=false;app.DisplayAlerts=0;app.AutomationSecurity=3;
            doc=app.Documents.Open(docx,ReadOnly:true,AddToRecentFiles:false);
            doc.ExportAsFixedFormat(xps,18);
        }
        finally
        {
            try{if(doc!=null){try{doc.Close(false);}finally{Marshal.FinalReleaseComObject(doc);}}}
            finally{if(app!=null){try{app.Quit(false);}finally{Marshal.FinalReleaseComObject(app);}}}
        }
    }
}
