ByeDPI for Windows
==================

TÜRKÇE
------
1. ZIP'i bir klasöre çıkarın (ByeDPI.exe ve ciadpi.exe aynı klasörde kalmalı).
2. ByeDPI.exe'yi çalıştırın ve Bağlan'a basın.
3. Engel kalkmadıysa Strateji listesinden internet sağlayıcınıza uygun olanı seçin.

- Bağlan, Windows proxy ayarını 127.0.0.1 üzerindeki yerel ByeDPI motoruna yönlendirir.
  Edge, Chrome ve Windows proxy ayarını kullanan diğer uygulamalar bunu otomatik kullanır.
- Firefox: Ayarlar > Ağ Ayarları > "Sistem proxy ayarlarını kullan".
- Bağlantıyı kes veya Çıkış, önceki proxy ayarınızı geri getirir. Uygulama çökerse
  bir sonraki açılışta ayar otomatik geri alınır.
- Site DNS ile engelleniyorsa: Windows Ayarlar > Ağ ve İnternet > bağlantınız > DNS
  sunucusu ataması > 1.1.1.1 ve "Şifreli (yalnızca DNS over HTTPS)".
- Trafik bilgisayarınızdan dışarıda bir sunucuya gitmez, veri toplanmaz.
- Windows SmartScreen "tanınmayan uygulama" uyarısı verirse: Ek bilgi > Yine de çalıştır.

ENGLISH
-------
1. Extract the ZIP to a folder (keep ByeDPI.exe and ciadpi.exe together).
2. Run ByeDPI.exe and press Connect.
3. If sites are still blocked, pick another Strategy preset.

- Connect points the Windows proxy at the local ByeDPI engine on 127.0.0.1.
  Edge, Chrome and other apps that use the Windows proxy pick it up automatically.
- Firefox: Settings > Network Settings > "Use system proxy settings".
- Disconnect or Exit restores your previous proxy setting. If the app crashes, the
  setting is restored the next time it starts.
- For DNS-based blocks, set DNS to 1.1.1.1 with "Encrypted (DNS over HTTPS only)" in
  Windows Settings > Network & internet.
- No traffic goes to any outside server and no data is collected.

Engine: ByeDPI by hufrea (https://github.com/hufrea/byedpi), MIT license, see LICENSE-byedpi.txt.
Source: https://github.com/barkeser2002/BarisKeser-ByeDPI (windows/ folder)
