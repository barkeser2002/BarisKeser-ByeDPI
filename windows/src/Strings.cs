using System.Globalization;

namespace ByeDPI.Windows
{
    internal static class S
    {
        public static readonly bool Tr = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "tr";

        private static string T(string tr, string en) => Tr ? tr : en;

        public static string Connect => T("Bağlan", "Connect");
        public static string Disconnect => T("Bağlantıyı kes", "Disconnect");
        public static string Connecting => T("Bağlanıyor…", "Connecting…");
        public static string StatusLabel => T("BAĞLANTI DURUMU", "CONNECTION STATUS");
        public static string Connected => T("Bağlı", "Connected");
        public static string Disconnected => T("Bağlı değil", "Disconnected");
        public static string Strategy => T("Strateji", "Strategy");
        public static string Custom => T("Özel", "Custom");
        public static string Port => T("Port", "Port");
        public static string SetProxy => T("Windows proxy ayarını otomatik yap", "Set the Windows proxy automatically");
        public static string StartWithWindows => T("Windows ile başlat", "Start with Windows");
        public static string AutoConnect => T("Açılınca otomatik bağlan", "Connect automatically on launch");
        public static string CloseToTray => T("Kapatınca bildirim alanında çalışsın", "Keep running in the tray when closed");
        public static string Log => T("Kayıt", "Log");
        public static string Show => T("Göster", "Show");
        public static string Exit => T("Çıkış", "Exit");
        public static string DnsHint => T(
            "İpucu: Site DNS ile engelliyse Windows Ayarlar → Ağ → DNS'i 1.1.1.1 ve \"Şifreli (DoH)\" yapın.",
            "Tip: if a site is blocked by DNS, set DNS to 1.1.1.1 with \"Encrypted (DoH)\" in Windows Settings → Network.");
        public static string ProxyOff => T(
            "Proxy ayarı kapalı: tarayıcıda SOCKS5 127.0.0.1:{0} girin.",
            "System proxy is off: set SOCKS5 127.0.0.1:{0} in your browser.");
        public static string MissingEngine => T(
            "ciadpi.exe bulunamadı. ByeDPI.exe ile aynı klasörde olmalı.",
            "ciadpi.exe was not found. It must be in the same folder as ByeDPI.exe.");
        public static string PortBusy => T(
            "{0} portu başka bir program tarafından kullanılıyor. Ayarlardan başka bir port seçin.",
            "Port {0} is used by another program. Pick another port.");
        public static string EngineStopped => T(
            "Motor beklenmedik şekilde durdu (kod {0}). Strateji argümanlarını kontrol edin.",
            "The engine stopped unexpectedly (code {0}). Check the strategy arguments.");
        public static string ProxyRecovered => T(
            "Önceki oturumdan kalan proxy ayarı geri alındı.",
            "Restored the proxy setting left over from the previous session.");
        public static string StillRunning => T(
            "ByeDPI bildirim alanında çalışmaya devam ediyor.",
            "ByeDPI keeps running in the notification area.");
        public static string Error => T("Hata", "Error");
    }
}
