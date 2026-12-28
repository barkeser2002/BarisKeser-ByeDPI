using System;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

namespace ByeDPI.Windows
{
    internal static class Program
    {
        private const string MutexName = "Local\\ByeDPI.Windows.Instance";
        private const string ShowEventName = "Local\\ByeDPI.Windows.Show";

        [STAThread]
        private static void Main(string[] args)
        {
            using (var mutex = new Mutex(true, MutexName, out bool first))
            {
                if (!first)
                {
                    // Already running: ask that instance to show its window.
                    try { EventWaitHandle.OpenExisting(ShowEventName).Set(); } catch { }
                    return;
                }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);

                var settings = AppSettings.Load();

                // A previous run may have crashed or been killed while the Windows proxy pointed
                // at the engine. Without the engine that proxy breaks the internet, so undo it.
                string note = null;
                if (settings.ProxySaved)
                {
                    SystemProxy.Restore(settings.Saved);
                    settings.ProxySaved = false;
                    settings.Save();
                    note = S.ProxyRecovered;
                }

                bool hidden = args.Any(a => string.Equals(a, "--tray", StringComparison.OrdinalIgnoreCase));
                var form = new MainForm(settings, hidden, note);

                using (var showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName))
                {
                    var t = new Thread(() =>
                    {
                        while (true)
                        {
                            showEvent.WaitOne();
                            try { form.BeginInvoke(new Action(form.ShowFromTray)); } catch { return; }
                        }
                    }) { IsBackground = true };
                    t.Start();

                    Application.Run(form);
                }
            }
        }
    }
}
