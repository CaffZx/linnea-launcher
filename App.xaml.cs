using System;
using System.Windows;

namespace FufuConsole
{
    public partial class App : Application
    {
        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);
            if (e.Args.Length > 0 && e.Args[0].Equals("--launch", StringComparison.OrdinalIgnoreCase))
            {
                int rc = Core.RunLaunchCli();
                Shutdown(rc);
                return;
            }
            MainWindow window = new MainWindow();
            window.Show();
        }
    }
}
