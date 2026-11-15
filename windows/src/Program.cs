using System;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

namespace ClaudeSwitch
{
    static class Program
    {
        /// <summary>
        ///   ClaudeSwitch.exe             start the tray app (or show the window if it's already running)
        ///   ClaudeSwitch.exe --cleanup   switch OFF and stop kirocc, then exit (used by the uninstaller)
        /// </summary>
        [STAThread]
        static int Main(string[] args)
        {
            AppPaths.EnsureDirs();

            if (args.Any(a => a.Equals("--cleanup", StringComparison.OrdinalIgnoreCase)))
            {
                TrayApp.Cleanup();
                return 0;
            }

            using (var mutex = new Mutex(true, @"Local\ClaudeSwitch.Instance", out bool createdNew))
            using (var showSignal = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\ClaudeSwitch.Show"))
            {
                if (!createdNew)
                {
                    showSignal.Set(); // ask the running instance to show its window
                    return 0;
                }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                using (var screen = System.Drawing.Graphics.FromHwnd(IntPtr.Zero))
                    UI.Theme.Init(screen.DpiX);
                Application.ThreadException += (s, e) =>
                {
                    AppPaths.Log("Unhandled: " + e.Exception);
                    MessageBox.Show(e.Exception.Message, AppPaths.AppName, MessageBoxButtons.OK, MessageBoxIcon.Error);
                };
                AppDomain.CurrentDomain.UnhandledException += (s, e) => AppPaths.Log("Fatal: " + e.ExceptionObject);

                Application.Run(new TrayApp(showSignal));
                GC.KeepAlive(mutex);
            }
            return 0;
        }
    }
}
