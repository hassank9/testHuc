using System.Windows;
namespace HucDoc;
public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        try
        {
            HucDoc.MainWindow.CleanOldPreviewCopies();
        }
        catch { /* temporary preview cleanup must not block startup */ }
        try
        {
            Db? nextDatabase = null;
            while (true)
            {
                Db db;
                if(nextDatabase!=null){db=nextDatabase;nextDatabase=null;}
                else
                {
                    var setup = new ConnectionWindow();
                    if (setup.ShowDialog() != true) break;
                    db = setup.Database!;
                }
                var auth = new LoginWindow(db);
                if (auth.ShowDialog() != true)
                    break;
                var main = new MainWindow(db, auth.User!);
                MainWindow = main;
                main.ShowDialog();
                if (!main.LoggedOut)
                    break;
                nextDatabase=main.NextConnection;
            }
        }
        catch (Exception ex) { Ui.Error(ex); }
        finally { Shutdown(); }
    }
}
