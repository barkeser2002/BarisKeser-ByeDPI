using System;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

namespace ByeDPI.Windows
{
    internal static class Program
    {
        private const string MutexName = "Local\\ByeDPI.Windows.Instance";
        private const string ShowEventName = "Local\\ByeDPI.Windows.Show";
        private const string ExitEventName = "Local\\ByeDPI.Windows.Exit";

        [STAThread]
        private static void Main(string[] args)
        {
            bool Has(string a) => args.Any(x => string.Equals(x, a, StringComparison.OrdinalIgnoreCase));

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            ThreadPool.SetMinThreads(64, 64);

            if (Has("--uninstall"))
            {
                Installer.Uninstall(Has("--quiet"));
                return;
            }

            // The downloaded exe is the installer: offer to install (or update) unless this already
            // is the installed copy, or the user asked for a portable run.
            bool justInstalled = Has("--installed");
            if (Has("--install") && !Installer.IsInstalledCopy)
            {
                // Silent install (scripts, winget): no questions.
                if (Installer.Install()) try { Process.Start(Installer.InstalledExe, "--installed --tray"); } catch { }
                return;
            }
            if (!Installer.IsInstalledCopy && !Has("--portable"))
            {
                string prompt = Installer.IsInstalled
                    ? string.Format(S.UpdatePrompt, InstalledVersion() ?? "?", Installer.Version)
                    : S.InstallPrompt;
                var answer = MessageBox.Show(prompt, "ByeDPI", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
                if (answer == DialogResult.Cancel) return;
                if (answer == DialogResult.Yes)
                {
                    if (Installer.Install())
                    {
                        try { Process.Start(Installer.InstalledExe, "--installed"); } catch { }
                        return;
                    }
                    // Install failed (message shown): fall through and run from here.
                }
            }

            using (var mutex = new Mutex(true, MutexName, out bool first))
            {
                if (!first)
                {
                    // Already running: ask that instance to show its window.
                    try { EventWaitHandle.OpenExisting(ShowEventName).Set(); } catch { }
                    return;
                }

                var settings = AppSettings.Load();

                // A previous run may have crashed or been killed while the Windows proxy pointed
                // at it. Without the engine that proxy breaks the internet, so undo it.
                string note = null;
                if (settings.ProxySaved)
                {
                    SystemProxy.Restore(settings.Saved);
                    settings.ProxySaved = false;
                    settings.Save();
                    note = S.ProxyRecovered;
                }

                var form = new MainForm(settings, Has("--tray"), note);

                using (var showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName))
                using (var exitEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ExitEventName))
                {
                    var t = new Thread(() =>
                    {
                        var handles = new WaitHandle[] { showEvent, exitEvent };
                        while (true)
                        {
                            int i;
                            try { i = WaitHandle.WaitAny(handles); } catch { return; }
                            try
                            {
                                if (i == 0) form.BeginInvoke(new Action(form.ShowFromTray));
                                else { form.BeginInvoke(new Action(form.ExitApp)); return; }
                            }
                            catch { return; }
                        }
                    }) { IsBackground = true };
                    t.Start();

                    if (justInstalled) form.Shown += (s, e) => form.NotifyInstalled();
                    Application.Run(form);
                }
            }
        }

        /// <summary>Asks a running ByeDPI to exit (restoring the proxy) and waits until it has.</summary>
        public static void CloseRunningInstance()
        {
            try { EventWaitHandle.OpenExisting(ExitEventName).Set(); }
            catch { return; } // nothing running

            for (int i = 0; i < 40; i++)
            {
                try { Mutex.OpenExisting(MutexName).Dispose(); }
                catch (WaitHandleCannotBeOpenedException) { break; }
                catch { break; }
                Thread.Sleep(250);
            }

            // Last resort: an old copy that did not react.
            foreach (var p in Process.GetProcessesByName("ByeDPI"))
            {
                try
                {
                    if (p.Id != Process.GetCurrentProcess().Id &&
                        string.Equals(p.MainModule?.FileName, Installer.InstalledExe, StringComparison.OrdinalIgnoreCase))
                    {
                        p.Kill();
                        p.WaitForExit(3000);
                    }
                }
                catch { }
            }
        }

        private static string InstalledVersion()
        {
            try
            {
                var v = FileVersionInfo.GetVersionInfo(Installer.InstalledExe);
                return v.FileMajorPart + "." + v.FileMinorPart + "." + v.FileBuildPart;
            }
            catch { return null; }
        }
    }
}
