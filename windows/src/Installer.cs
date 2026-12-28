using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace ByeDPI.Windows
{
    /// <summary>
    /// ByeDPI.exe installs itself: per-user, no admin. Copies itself to
    /// %LOCALAPPDATA%\Programs\ByeDPI, adds Start menu and desktop shortcuts and an entry in
    /// Settings → Apps (uninstall), then starts the installed copy.
    /// </summary>
    internal static class Installer
    {
        public static readonly string DataDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ByeDPI");
        public static readonly string InstallDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "ByeDPI");
        public static readonly string InstalledExe = Path.Combine(InstallDir, "ByeDPI.exe");

        private const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\ByeDPI";
        private static string StartMenuLnk => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.Programs), "ByeDPI.lnk");
        private static string DesktopLnk => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "ByeDPI.lnk");

        public static string CurrentExe => Application.ExecutablePath;

        public static bool IsInstalledCopy =>
            string.Equals(Path.GetFullPath(CurrentExe), Path.GetFullPath(InstalledExe), StringComparison.OrdinalIgnoreCase);

        public static bool IsInstalled => File.Exists(InstalledExe);

        public static string Version
        {
            get
            {
                var v = Assembly.GetExecutingAssembly().GetName().Version;
                return v.Major + "." + v.Minor + "." + v.Build;
            }
        }

        /// <summary>Installs (or updates) and returns true on success.</summary>
        public static bool Install()
        {
            try
            {
                Program.CloseRunningInstance();
                Directory.CreateDirectory(InstallDir);

                string tmp = InstalledExe + ".new";
                File.Copy(CurrentExe, tmp, true);
                for (int i = 0; ; i++)
                {
                    try
                    {
                        if (File.Exists(InstalledExe)) File.Delete(InstalledExe);
                        File.Move(tmp, InstalledExe);
                        break;
                    }
                    catch (IOException) when (i < 20) { Thread.Sleep(250); }
                }

                CreateShortcut(StartMenuLnk);
                CreateShortcut(DesktopLnk);

                using (var k = Registry.CurrentUser.CreateSubKey(UninstallKey))
                {
                    k.SetValue("DisplayName", "ByeDPI");
                    k.SetValue("DisplayVersion", Version);
                    k.SetValue("Publisher", "Barış Keser");
                    k.SetValue("DisplayIcon", InstalledExe + ",0");
                    k.SetValue("InstallLocation", InstallDir);
                    k.SetValue("UninstallString", "\"" + InstalledExe + "\" --uninstall");
                    k.SetValue("QuietUninstallString", "\"" + InstalledExe + "\" --uninstall --quiet");
                    k.SetValue("URLInfoAbout", MainForm.RepoUrl);
                    k.SetValue("NoModify", 1, RegistryValueKind.DWord);
                    k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                    k.SetValue("EstimatedSize", (int)(new FileInfo(InstalledExe).Length / 1024) + 200, RegistryValueKind.DWord);
                    k.SetValue("InstallDate", DateTime.Now.ToString("yyyyMMdd"));
                }

                // Start with Windows is on by default for a fresh install.
                // An existing choice is kept, but re-pointed at the installed copy.
                var settings = AppSettings.Load();
                if (!settings.FirstRunDone || AppSettings.StartWithWindows)
                {
                    try { AppSettings.SetStartWithWindows(true, InstalledExe); } catch { }
                }
                return true;
            }
            catch (Exception ex)
            {
                MessageBox.Show(S.InstallFailed + "\n\n" + ex.Message, "ByeDPI", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return false;
            }
        }

        public static void Uninstall(bool quiet)
        {
            if (!quiet && MessageBox.Show(S.UninstallConfirm, "ByeDPI", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;

            Program.CloseRunningInstance();

            // Put the user's proxy back if a run left it pointing at us.
            var settings = AppSettings.Load();
            if (settings.ProxySaved) SystemProxy.Restore(settings.Saved);

            try { AppSettings.SetStartWithWindows(false, null); } catch { }
            TryDelete(StartMenuLnk);
            TryDelete(DesktopLnk);
            try { Registry.CurrentUser.DeleteSubKeyTree(UninstallKey, false); } catch { }
            try { Directory.Delete(DataDir, true); } catch { }
            try { Directory.Delete(AppSettings.Dir, true); } catch { }

            // The running exe cannot delete itself; cmd does it after we exit.
            try
            {
                Process.Start(new ProcessStartInfo("cmd.exe",
                    "/c ping 127.0.0.1 -n 3 >nul & rmdir /s /q \"" + InstallDir + "\"")
                {
                    CreateNoWindow = true,
                    UseShellExecute = false,
                    WindowStyle = ProcessWindowStyle.Hidden,
                });
            }
            catch { }

            if (!quiet) MessageBox.Show(S.Uninstalled, "ByeDPI", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private static void CreateShortcut(string path)
        {
            try
            {
                var t = Type.GetTypeFromProgID("WScript.Shell");
                object shell = Activator.CreateInstance(t);
                object lnk = t.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { path });
                var lt = lnk.GetType();
                lt.InvokeMember("TargetPath", BindingFlags.SetProperty, null, lnk, new object[] { InstalledExe });
                lt.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, lnk, new object[] { InstallDir });
                lt.InvokeMember("IconLocation", BindingFlags.SetProperty, null, lnk, new object[] { InstalledExe + ",0" });
                lt.InvokeMember("Description", BindingFlags.SetProperty, null, lnk, new object[] { "ByeDPI" });
                lt.InvokeMember("Save", BindingFlags.InvokeMethod, null, lnk, null);
            }
            catch { }
        }

        private static void TryDelete(string path)
        {
            try { if (File.Exists(path)) File.Delete(path); } catch { }
        }
    }
}
