using System.Globalization;

namespace ByeDPI.Windows
{
    internal static class S
    {
        public static readonly bool Tr = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "tr";

        private static string T(string tr, string en) => Tr ? tr : en;

        public static string Connect => T("Bağlan", "Connect");
        public static string Disconnect => T("Bağlantıyı kes", "Disconnect");
        public static string Scanning => T("Aranıyor…", "Scanning…");
        public static string StatusLabel => T("BAĞLANTI DURUMU", "CONNECTION STATUS");
        public static string Connected => T("Bağlı", "Connected");
        public static string Disconnected => T("Bağlı değil", "Disconnected");
        public static string ScanningLong => T("Sağlayıcınıza uygun strateji aranıyor…", "Finding the strategy that works on your network…");
        public static string Strategy => T("Strateji", "Strategy");
        public static string Auto => T("Otomatik (önerilen)", "Automatic (recommended)");
        public static string Custom => T("Özel", "Custom");
        public static string ExtraName => T("Ek strateji {0}", "Extra strategy {0}");
        public static string Rescan => T("Yeniden tara", "Scan again");
        public static string Port => T("Port", "Port");
        public static string SetProxy => T("Windows proxy ayarını otomatik yap", "Set the Windows proxy automatically");
        public static string UseDoh => T("Şifreli DNS (DoH) ile DNS engelini aş", "Bypass DNS blocks with encrypted DNS (DoH)");
        public static string StartWithWindows => T("Windows ile başlat", "Start with Windows");
        public static string AutoConnect => T("Açılınca otomatik bağlan", "Connect automatically on launch");
        public static string CloseToTray => T("Kapatınca bildirim alanında çalışsın", "Keep running in the tray when closed");
        public static string Show => T("Göster", "Show");
        public static string Exit => T("Çıkış", "Exit");
        public static string AutoFound => T("Bulunan strateji: {0} ({1}/{2} site açıldı)", "Found strategy: {0} ({1}/{2} sites opened)");
        public static string AutoNone => T(
            "Hiçbir strateji test sitelerini açamadı. İnternet bağlantınızı kontrol edin; genel strateji kullanılıyor.",
            "No strategy opened the test sites. Check your internet connection; using the general strategy.");
        public static string AutoPending => T("Bağlan'a basınca en uygun strateji otomatik bulunur.", "The best strategy is found automatically when you connect.");
        public static string ProxyOff => T(
            "Proxy ayarı kapalı: uygulamada proxy olarak 127.0.0.1:{0} (HTTP veya SOCKS5) girin.",
            "System proxy is off: set 127.0.0.1:{0} (HTTP or SOCKS5) as the proxy in your app.");
        public static string MissingEngine => T("ByeDPI motoru bulunamadı.", "The ByeDPI engine was not found.");
        public static string PortBusy => T(
            "{0} portu başka bir program tarafından kullanılıyor. Başka bir port seçin.",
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

        // Installer
        public static string InstallPrompt => T(
            "ByeDPI bilgisayarınıza kurulsun mu?\n\nBaşlat menüsüne ve masaüstüne kısayol eklenir, Windows ile birlikte açılır. Yönetici izni gerekmez.\n\nEvet: kur ve başlat\nHayır: kurmadan bir kez çalıştır",
            "Install ByeDPI on this computer?\n\nAdds Start menu and desktop shortcuts and starts with Windows. No admin rights needed.\n\nYes: install and start\nNo: run once without installing");
        public static string UpdatePrompt => T(
            "ByeDPI {0} kurulu. {1} sürümüne güncellensin mi?",
            "ByeDPI {0} is installed. Update to {1}?");
        public static string InstallFailed => T("Kurulum tamamlanamadı.", "Installation failed.");
        public static string UninstallConfirm => T(
            "ByeDPI kaldırılsın mı? Ayarlarınız silinir ve proxy ayarı eski hâline getirilir.",
            "Uninstall ByeDPI? Your settings are removed and the proxy setting is restored.");
        public static string Uninstalled => T("ByeDPI kaldırıldı.", "ByeDPI was uninstalled.");
        public static string Installed => T("ByeDPI kuruldu ve bağlanıyor.", "ByeDPI is installed and connecting.");
    }
}
