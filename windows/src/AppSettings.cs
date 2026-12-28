using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Microsoft.Win32;

namespace ByeDPI.Windows
{
    /// <summary>Settings stored as key=value lines in %APPDATA%\ByeDPI\settings.ini.</summary>
    internal sealed class AppSettings
    {
        public const int AutoPreset = -2;
        public const int CustomPreset = -1;

        public static readonly string Dir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ByeDPI");
        private static readonly string FilePath = Path.Combine(Dir, "settings.ini");

        public int Preset = AutoPreset;   // AutoPreset, CustomPreset, or an index into Presets.All
        public string CustomArgs = Presets.All[0].Args;
        public string AutoArgs = "";      // strategy found by the automatic scan
        public string AutoName = "";
        public int Port = 1080;
        public bool SetSystemProxy = true;
        public bool UseDoh = true;
        public bool AutoConnect = true;
        public bool CloseToTray = true;
        public bool FirstRunDone = false;

        // Proxy settings saved before we changed them. Kept on disk so a crash can be undone.
        public bool ProxySaved = false;
        public ProxySnapshot Saved = new ProxySnapshot();

        public string Args
        {
            get
            {
                if (Preset == AutoPreset) return string.IsNullOrWhiteSpace(AutoArgs) ? Presets.All[0].Args : AutoArgs;
                if (Preset == CustomPreset) return CustomArgs;
                return Presets.All[Preset].Args;
            }
        }

        public static AppSettings Load()
        {
            var s = new AppSettings();
            try
            {
                if (!File.Exists(FilePath)) return s;
                var d = new Dictionary<string, string>();
                foreach (var line in File.ReadAllLines(FilePath, Encoding.UTF8))
                {
                    int eq = line.IndexOf('=');
                    if (eq > 0) d[line.Substring(0, eq).Trim()] = line.Substring(eq + 1);
                }
                s.Preset = Int(d, "preset", s.Preset);
                if (s.Preset < AutoPreset || s.Preset >= Presets.All.Length) s.Preset = AutoPreset;
                s.CustomArgs = Str(d, "custom_args", s.CustomArgs);
                s.AutoArgs = Str(d, "auto_args", "");
                s.AutoName = Str(d, "auto_name", "");
                s.Port = Int(d, "port", s.Port);
                if (s.Port < 1 || s.Port > 65535) s.Port = 1080;
                s.SetSystemProxy = Bool(d, "set_system_proxy", s.SetSystemProxy);
                s.UseDoh = Bool(d, "use_doh", s.UseDoh);
                s.AutoConnect = Bool(d, "auto_connect", s.AutoConnect);
                s.CloseToTray = Bool(d, "close_to_tray", s.CloseToTray);
                s.FirstRunDone = Bool(d, "first_run_done", false);
                s.ProxySaved = Bool(d, "proxy_saved", false);
                s.Saved.Flags = Int(d, "saved_flags", Native.PROXY_TYPE_DIRECT);
                s.Saved.Server = Str(d, "saved_server", "");
                s.Saved.Bypass = Str(d, "saved_bypass", "");
                s.Saved.AutoConfigUrl = Str(d, "saved_pac", "");
            }
            catch { /* broken file: fall back to defaults */ }
            return s;
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(Dir);
                var sb = new StringBuilder();
                void W(string k, object v) => sb.Append(k).Append('=')
                    .Append(Convert.ToString(v, CultureInfo.InvariantCulture).Replace("\r", " ").Replace("\n", " ")).Append("\r\n");
                W("preset", Preset);
                W("custom_args", CustomArgs);
                W("auto_args", AutoArgs);
                W("auto_name", AutoName);
                W("port", Port);
                W("set_system_proxy", SetSystemProxy ? 1 : 0);
                W("use_doh", UseDoh ? 1 : 0);
                W("auto_connect", AutoConnect ? 1 : 0);
                W("close_to_tray", CloseToTray ? 1 : 0);
                W("first_run_done", FirstRunDone ? 1 : 0);
                W("proxy_saved", ProxySaved ? 1 : 0);
                W("saved_flags", Saved.Flags);
                W("saved_server", Saved.Server);
                W("saved_bypass", Saved.Bypass);
                W("saved_pac", Saved.AutoConfigUrl);
                string tmp = FilePath + ".tmp";
                File.WriteAllText(tmp, sb.ToString(), new UTF8Encoding(false));
                if (File.Exists(FilePath)) File.Replace(tmp, FilePath, null);
                else File.Move(tmp, FilePath);
            }
            catch { /* settings are a convenience; never crash on them */ }
        }

        private static string Str(Dictionary<string, string> d, string k, string def) => d.TryGetValue(k, out var v) ? v : def;
        private static int Int(Dictionary<string, string> d, string k, int def) =>
            d.TryGetValue(k, out var v) && int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out var i) ? i : def;
        private static bool Bool(Dictionary<string, string> d, string k, bool def) => d.TryGetValue(k, out var v) ? v.Trim() == "1" : def;

        // ---- Start with Windows (HKCU Run key, no admin needed) ----

        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string RunName = "ByeDPI";

        public static bool StartWithWindows
        {
            get
            {
                using (var k = Registry.CurrentUser.OpenSubKey(RunKey))
                    return k?.GetValue(RunName) is string v && v.Length > 0;
            }
        }

        public static void SetStartWithWindows(bool on, string exe)
        {
            using (var k = Registry.CurrentUser.CreateSubKey(RunKey))
            {
                if (on) k.SetValue(RunName, "\"" + (exe ?? System.Windows.Forms.Application.ExecutablePath) + "\" --tray");
                else k.DeleteValue(RunName, false);
            }
        }
    }

    internal sealed class Preset
    {
        public string NameTr, NameEn, Args;
        public Preset(string tr, string en, string args) { NameTr = tr; NameEn = en; Args = args; }
    }

    internal static class Presets
    {
        // Same presets as the Android app (res/values/arrays.xml).
        public static readonly Preset[] All =
        {
            new Preset("Genel", "General", "--split 1 --disorder 3+s --mod-http=h,d --auto=torst --tlsrec 1+s"),
            new Preset("Türk Telekom / Kablonet", "Türk Telekom / Kablonet", "--fake 1+s --ttl 4 --split 1 --disorder 3+s --auto=torst --tlsrec 1+s"),
            new Preset("Turkcell Superonline", "Turkcell Superonline", "--fake 1+s --ttl 3 --fake-sni www.google.com --fake-tls-mod rand --auto=torst --tlsrec 1+s"),
            new Preset("Superonline (TTL'siz)", "Superonline (no TTL)", "--split 2 --disorder 3+s --mod-http=h,d --auto=torst --tlsrec 1+s"),
            new Preset("Vodafone / Mobil", "Vodafone / Mobile", "--split 2 --disorder 1+s --auto=torst --tlsrec 1+s"),
        };

        // Extra candidates the automatic scan also tries.
        public static readonly string[] Extra =
        {
            "--disorder 1 --auto=torst --tlsrec 1+s",
            "--split 1+s --disorder 3+s --tlsrec 3+s --auto=torst",
            "--oob 1 --auto=torst --tlsrec 1+s",
            "--fake -1 --ttl 8 --auto=torst --tlsrec 1+s",
            "--tlsrec 1+s --split 1+s",
        };
    }
}
