# Geçiver şartnamesi (v1)

Windows tepsi uygulaması: Alt+Tab'ın yerine geçen, pencere önizlemeli, aranabilir pencere değiştirici. Bu klasör (proje kökü) tek başına bir projedir; dışındaki hiçbir şeye dokunma.

## İşlev referansı
Bu uygulamanın işlev referansı Alt-Tab Terminator gibi pencere değiştiricilerin işlevidir: Alt+Tab'ı yakalayıp kendi geçiş penceresini göstermek, canlı pencere önizlemeleri, en son kullanılana göre sıralama, yazarak arama, aynı uygulamanın pencereleri arasında geçiş, geçiş penceresinden pencere kapatma. Sadece bu işlevi örnek al. Ad, simge, arayüz, renkler, metinler ve kod tamamen bize ait olacak; hiçbirini taklit etme.

### Kapsam dışı (v1'de YAPMA)
Sanal masaüstü yönetimi (yalnız geçerli masaüstünün pencereleri listelenir), pencere gruplama/sekmeleme, uygulama başına kurallar, fare hareketleri, görev çubuğu değiştirme, eklenti sistemi, işlem sonlandırma (yalnız pencereye kapat iletisi gönderilir), ağ ve telemetri.

## Önkoşul
`dotnet --list-sdks` çalıştır. .NET 8 SDK yoksa DUR ve kullanıcıya söyle, kendin kurma. Geliştirme Windows'ta yapılır.

## İş bölümü
- **Claude** (yazıldı, DERLENMEDİ): `Geciver.Core` (mantık: pencere süzme, MRU sırası, arama, geçiş oturumu, ızgara yerleşimi, **klavye durum makinesi**, ayarlar) ve `Geciver.Tests`, `CONTRACT.md`, `Geciver.sln`.
- **Antigravity**: `Geciver.App` (WPF; Win32 etkileşimi, klavye kancası, geçiş penceresi, tepsi, ayarlar penceresi), arayüze/Win32'ye özel testler (ayrı dosyalarda), README, MANUEL-TEST.
- Ayrıntı: CONTRACT.md. Çekirdekte olan mantığı arayüzde yeniden yazma.

## Teknoloji
C# / .NET 8, WPF (net8.0-windows), MVVM. Win32 için P/Invoke (NuGet paketi gerekmiyor; gerekirse yalnız MIT/Apache/BSD). Ağ ve telemetri YOK.

## Özellikler (v1)
1. **Alt+Tab yakalama:** düşük seviyeli klavye kancası (`WH_KEYBOARD_LL`) olayları `SwitcherInputMachine.Handle`'a verir; `Swallow` true ise tuşu yutar. Kanca geri çağrısı son derece hızlı olmalı (yalnız Handle çağır, işi arayüz iş parçacığına kuyruğa at). Alt+Tab basılıyken sistemin kendi geçişi açılmamalı.
2. **Pencere listesi:** `EnumWindows` + stil/cloaked (`DwmGetWindowAttribute DWMWA_CLOAKED`)/sahip/işlem adı/sınıf adı/monitör bilgisiyle `WindowInfo` doldur; `WindowFilter` ile süz; `MruTracker` ile sırala (başlangıçta z-sırasıyla tohumla; `EVENT_SYSTEM_FOREGROUND` WinEvent kancasıyla `RecordActivation` çağır).
3. **Geçiş penceresi:** her zaman üstte, görev çubuğunda görünmeyen, odak çalmayan (fare/klavye kanca üzerinden yönetilir), etkin monitörün ortasında; `GridLayout` ile kart ızgarası; her kart: DWM canlı önizleme (`DwmRegisterThumbnail`; alamazsa simge), uygulama simgesi, başlık, işlem adı; seçili kart vurgulu; dar/çok pencerede dikey kaydırma. Arama yazılınca üstte arama kutusu ve sonuç sayısı; sonuç yoksa "Eşleşen pencere yok". Tema: koyu/açık/sistem. Yüksek DPI ve çoklu monitörde doğru boyut.
4. **Davranış** (Core'daki `SwitcherSession` + `SwitcherInputMachine`): Alt+Tab → ilk seçim bir önceki pencere; Tab/Shift+Tab ileri/geri; ok tuşları; Alt'ı bırakınca seçili pencereyi etkinleştir; Esc iptal; Enter onay; yazarak ara; Delete seçili pencereyi kapat (`WM_CLOSE` gönder, listeden çıkar; onay sorma, işlem SONLANDIRMA); Alt+` (ayarlanabilir tuş) yalnız ön plandaki uygulamanın pencerelerini gösterir; fare: üstüne gelince seç, tıklayınca etkinleştir, orta tuş kapat.
5. **Pencere etkinleştirme:** küçültülmüşse geri yükle (`SW_RESTORE`), `SetForegroundWindow`; güvenilir çalışması için gerekli ince ayarları (Alt basılıyken ön plana alma kısıtı) araştırıp uygula. Alt bırakılırken `SuppressMenuActivation` true ise Alt'ın menü çubuğunu etkinleştirmesini engelle (örn. sahte bir tuş vuruşu enjekte et).
6. **Tepsi:** durum, "Alt+Tab'ı devral" aç/kapa, Ayarlar, Çıkış. Başlangıçta `--guvenli` bağımsız değişkeni verilirse kanca kurulmaz.
7. **Ayarlar penceresi (Türkçe):** `SwitcherSettings` alanları (devral, küçültülenleri dahil et, tüm monitörler, önizleme, tam ekranda devre dışı, tema, Windows ile başlat, dışlanan uygulamalar listesi: çalışan işlemlerden seç). Ayarlar `%AppData%\Geciver\settings.json` (Core yazar/okur).

## Güvenlik ve kararlılık kuralları (kesin)
- Kanca geri çağrısında istisna oluşursa yut ve tuşu GEÇİR; hiçbir koşulda Alt/Shift/Ctrl/Win tuşlarını yutma (zaten durum makinesi yutmaz).
- Takılı kalma koruması: oturum kilitlenince/açılınca, geçiş penceresi herhangi bir yolla kapanınca, uygulama çıkarken `Reset()`; geçiş penceresi 60 sn girdi almadan açık kalırsa kendiliğinden iptal; çıkışta kanca mutlaka kaldırılır.
- `DisableWhenFullscreen` açıkken tam ekran uygulama (oyun) öndeyse `machine.Enabled=false` (sistem Alt+Tab'ı çalışır).
- Yönetici izni İSTEME. Yükseltilmiş (yönetici) bir pencere öndeyken klavye olayları gelmeyebilir; bu sınırı README'ye yaz, çözmeye çalışma.
- Pencere başlıkları gizli olabilir: başlıkları diske/günlüğe YAZMA, ağa gönderme. Günlük gerekiyorsa yalnız hata türleri ve sayılar.
- Pencere kapatma yalnız `WM_CLOSE` (nazik); asla `TerminateProcess`/`taskkill`.
- Testler kullanıcının gerçek pencerelerine/uygulamalarına DOKUNMAZ: kendi başlattığı yardımcı pencere/işlemleri kullanır ve temizler.
- Telif: Alt-Tab Terminator veya başka uygulamanın adını, simgesini, görselini, kodunu kopyalama.

## Doğrulama (bitiş ölçütleri)
- `dotnet build -c Release` hatasız; `dotnet test` hepsi geçmeli (Core testleri + arayüze özel testler; etkileşimli masaüstü gerektirenler `[Trait("Category","Interactive")]` ile ayrılır ve MANUEL-TEST'te anlatılır).
- Arayüze özel otomatik testler: (a) kendi yardımcı pencereleriyle gerçek `EnumWindows` listesi doğru alanları üretir (başlık, işlem adı, minimize, araç penceresi, sahipli pencere süzülmesi); (b) MRU, yardımcı pencereler etkinleştirildikçe doğru sıralanır; (c) pencere etkinleştirme yardımcı pencereyi gerçekten ön plana getirir (masaüstü yoksa atla); (d) `WM_CLOSE` yardımcı pencereyi kapatır, işlem sonlandırılmaz; (e) kanca kurulu iken `SendInput` ile enjekte edilen Alt+Tab geçişi açar ve sistem geçişini bastırır (Interactive).
- Ölçümler (README'ye gerçek değerleri yaz): pencere listesi toplama süresi (kaç pencere ile), Alt+Tab basışından geçiş penceresinin ilk karesine süre (hedef < 150 ms, ölçüm yöntemini yaz), kanca geri çağrısı süresi (ortalama ve en yüksek; hedef < 1 ms; `Handle` için 1 milyon olaylık mikro ölçüm de ekle).
- `README.md` (kurulum, derleme, kullanım, kısayollar, güvenlik kuralları, ölçümler, bilinen sınırlar: yönetici pencereler, sanal masaüstleri) ve `docs/MANUEL-TEST.md` (Alt+Tab, Shift+Tab, arama, Delete ile kapatma, Alt+`, çoklu monitör, %125/%150 DPI, küçültülmüş pencere, tam ekran oyunda devre dışı, oturum kilitleme, `--guvenli`).

## Çalışma kuralları
- `docs/PLAN.md` içinde kilometre taşları; her taşta build+test, Türkçe commit (yalnız kendi değiştirdiğin dosyalar); push etme; proje klasörü dışına dokunma.
- Belirsizlikleri bu dosyanın sonuna "Varsayımlar" başlığı altında yaz.
