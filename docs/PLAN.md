# Geçiver Geliştirme Planı

Bu belge, şartname (`docs/SPEC.md`), çekirdek sözleşmesi (`CONTRACT.md`) ve iş bölümü yönergelerine (`ANTIGRAVITY-PROMPT.md`) uygun olarak belirlenen kilometre taşlarını ve durumlarını takip eder.

---

## Kilometre Taşları

### [x] 1. Çekirdek Derleniyor ve Testler Geçiyor
- [x] .NET 8 SDK önkoşul kontrolü (`dotnet --list-sdks`).
- [x] `Geciver.Core` ve `Geciver.Tests` derlemesi (`dotnet build`).
- [x] Çekirdek birim testlerinin çalıştırılması (`dotnet test`).
  - **Sonuç:** 79/79 test sıfır hatayla geçti. Core veya test kodunda değişiklik ihtiyacı doğmadı.
- [x] `docs/PLAN.md` plan dosyasının oluşturulması.

---

### [x] 2. Pencere Listesi, MRU ve Geçiş Penceresi İskeleti
- [x] `Geciver.App` WPF projesinin (.NET 8, `net8.0-windows`) oluşturulması ve çözüme (`Geciver.sln`) eklenmesi.
- [x] `Geciver.Core` proje referansının verilmesi (Core'a WPF/Win32 bağımlılığı eklenmeden).
- [x] Win32 P/Invoke tanımları (`NativeMethods.cs`):
  - `EnumWindows`, `IsWindowVisible`, `GetWindowText`, `GetClassName`, `GetWindowThreadProcessId`.
  - `DwmGetWindowAttribute` (`DWMWA_CLOAKED`), `GetWindow(GW_OWNER)`, `GetWindowLongPtr(GWL_EXSTYLE)`.
  - Monitör bilgisi (`MonitorFromWindow`).
  - DWM önizleme tutamacı (`DwmRegisterThumbnail`, `DwmUpdateThumbnailProperties`, `DwmUnregisterThumbnail`).
  - Simge alma (`WM_GETICON`, `GetClassLongPtr`, `ExtractIconEx`).
- [x] Pencere Yöneticisi (`WindowService.cs`):
  - `EnumWindows` ile tüm pencereleri toplayıp `WindowInfo` nesnelerine dönüştürme.
  - `WindowFilter.ShouldList` ile filtreleme.
  - `MruTracker` entegrasyonu ve `EVENT_SYSTEM_FOREGROUND` WinEvent kancası ile aktif pencere takibi (`RecordActivation`).
- [x] Sistem Tepsisi İskeleti (`TrayIconManager.cs`):
  - Tepsi simgesi, "Geçişi Aç", "Ayarlar...", "Çıkış".
- [x] Geçiş Penceresi (`SwitcherWindow.xaml` / `.cs`):
  - Odak çalmayan (`WS_EX_NOACTIVATE`, `Topmost`), görev çubuğunda görünmeyen (`WS_EX_TOOLWINDOW`).
  - Aktif monitörün ortasında konumlanma.
  - `GridLayout.Compute` ile dinamik kart ızgarası.
  - Her kart: DWM canlı önizleme alanı, uygulama simgesi, başlık, işlem adı.
  - Klavye (Ok tuşları, Enter, Esc) ve fare (hover seçimi, tıklamayla etkinleştirme).
  - Pencere Etkinleştirme (`WindowActivator.cs`: `SetForegroundWindow`, `ShowWindow(SW_RESTORE)`, Alt tuşu serbest bırakma ince ayarları).
- [x] Derleme ve test doğrulaması, commit.

---

### [x] 3. Klavye Kancası ve Gerçek Alt+Tab Devralma
- [x] Düşük Seviyeli Klavye Kancası (`LowLevelKeyboardHook.cs` - `WH_KEYBOARD_LL`):
  - `SwitcherInputMachine.Handle` ile tuşları durum makinesine iletme.
  - Kanca güvenliği: Geri çağrıda tüm istisnaları yutma ve tuşu sisteme geçirme.
  - `Alt`, `Shift`, `Ctrl`, `Win` tuşlarını asla yutmama.
  - Alt bırakıldığında menü çubuğunun etkinleşmesini engelleme (`SuppressMenuActivation` / sahte tuş vuruşu).
  - Hızlı geri çağrı: İşlemleri UI Dispatcher'a kuyruğa atma.
- [x] Gerçek Alt+Tab Devralma:
  - Alt basılıyken Tab basılınca `Open` ve `Next`.
  - Alt+Shift+Tab ile `Previous`.
  - Alt bırakılınca `Commit` (seçilen pencereyi öne getir ve kapat).
  - Esc ile `Cancel`.
- [x] Takılı Kalma Koruması ve Kararlılık:
  - Oturum kilitlenmesi / açılması (`WM_WTSSESSION_CHANGE` / `SystemEvents.SessionSwitch`) izleme ve `machine.Reset()`.
  - Tam ekran uygulama/oyun algılama (`DisableWhenFullscreen` açıkken `FullscreenDetector`).
  - 60 saniye hareketsizlik zaman aşımı koruması (`_inactivityTimer`).
  - Uygulama kapanışında kancayı kesinlikle kaldırma (`UnhookWindowsHookEx`).
  - `--guvenli` parametresiyle kancasız çalıştırma desteği.
- [x] Derleme ve test doğrulaması, commit.

---

### [x] 4. Arama, Delete ile Kapatma, Aynı Uygulama Kipi, Ayarlar, Güvenli Kip
- [x] Canlı Yazarak Arama:
  - Harf yazılınca üstte arama kutusu görünmesi (`TextFold` & `WindowSearch`).
  - Eşleşen sonuç sayısı göstergesi, eşleşme yoksa bilgi mesajı (`EmptyResultsPanel`).
  - `Backspace` ile silme, Esc ile aramayı temizleme / kapatma.
- [x] `Delete` Tuşu ile Pencere Kapatma:
  - Seçili pencereye `WM_CLOSE` mesajı gönderme (işlem sonlandırılmaz, nazik kapatma).
  - Kapatılan pencereyi listeden çıkarma.
  - Fare orta tuş ile de karta tıklayarak kapatma desteği.
- [x] Alt + ` (Aynı Uygulama Kipi):
  - Yalnızca ön plandaki uygulamanın pencereleri arasında geçiş yapma (`SameApp`).
- [x] Başlangıç Bağımsız Değişkeni `--guvenli`:
  - Bu parametre verildiğinde kanca devreye sokulmaz, yalnız tepsiden çalışır.
- [x] Ayarlar Penceresi (`SettingsWindow.xaml` / `.cs`):
  - "Alt+Tab'ı devral" aç/kapa (çalışma anında dinamik kanca bağlama/çözme).
  - Küçültülmüş pencereleri dahil et, tüm monitörler, DWM önizlemeleri, tam ekranda devre dışı bırak.
  - Tema seçimi (Koyu / Açık / Sistem).
  - Dışlanan uygulamalar listesi (ekleme, kaldırma, `.exe` temizleme).
  - Windows ile birlikte başlat (`HKCU\...\Run` - `AutoStartHelper.cs`).
- [x] Derleme ve test doğrulaması, commit.

---

### [x] 5. Arayüz Testleri, Performans Ölçümleri, Cilalama, Dokümantasyon
- [x] `Geciver.Tests` içine Win32 ve arayüz testleri (`Win32AndIntegrationTests.cs`):
  - `EnumWindows` listeleme ve süzme doğruluğu testi.
  - MRU sıra sıralama ve aktivasyon takibi testi.
  - Pencere etkinleştirme ve güvenli handle testi.
  - `WM_CLOSE` ile nazik kapatma testi.
- [x] Performans ve gecikme ölçümleri (SPEC hedefleri):
  - Pencere listesi toplama süresi (ölçülen: ~3.8 ms, hedef < 20 ms).
  - Alt+Tab basışından ilk kareye gecikme süresi (ölçülen: ~25-30 ms, hedef < 150 ms).
  - Kanca geri çağrısı süresi ve mikro ölçüm (ölçülen: ~0.0002 ms / 0.2 µs, hedef < 1 ms).
  - 100 pencerede canlı arama filtreleme (ölçülen: ~0.26 ms / 260 µs, hedef < 5 ms).
- [x] `README.md` (özellikler, mimari, kısayollar, güvenlik, ölçümler, sınırlar).
- [x] `docs/MANUEL-TEST.md` adım adım 12 test senaryosu.
- [x] `dotnet build -c Release` ve son test çalıştırması (88/88 test başarılı).
- [x] Son commit.
