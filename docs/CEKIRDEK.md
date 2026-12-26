# Çekirdek (Core) sözleşmesi

Core Win32'ye ve WPF'ye bağımlı DEĞİLDİR; tüm Windows etkileşimi `Geciver.App` içindedir. Çekirdekteki mantığı arayüzde yeniden yazma; ihtiyaç çıkarsa Core'a ekle ve bu dosyayı güncelle.

## Windows (`Geciver.Core.Windows`)
- `WindowInfo(Handle, Title, ProcessName, ProcessId, ClassName, IsVisible, IsMinimized, IsCloaked, IsToolWindow, IsAppWindow, HasOwner, MonitorIndex)`: arayüz Win32'den doldurur. `IsToolWindow` = WS_EX_TOOLWINDOW, `IsAppWindow` = WS_EX_APPWINDOW, `HasOwner` = GetWindow(GW_OWNER) != 0, `IsCloaked` = DWMWA_CLOAKED != 0, `ProcessName` .exe'siz veya .exe'li olabilir.
- `SwitcherOptions` (`SwitcherSettings.ToOptions(ownPid, currentMonitorIndex)` üretir), `WindowFilter.ShouldList/Filter/SameProcess/StripExe`.
- `MruTracker`: `RecordActivation(hwnd)` (ön plan değişince), `Sort(windows)` (MRU sıra, görülmeyenler z-sırasıyla sonda), `Prune`.

## Search (`Geciver.Core.Search`)
`TextFold.Fold` (Türkçe duyarsız), `WindowSearch.Score/Filter`.

## Session (`Geciver.Core.Session`)
- `SwitcherSession(windowsInMruOrder, reverse, firstIsCurrent)`: `Visible`, `SelectedIndex`, `Selected`, `Next/Previous/MoveRow(rows, columns)/SelectIndex`, `SetQuery/AppendChar/Backspace`, `RemoveSelected/Remove(handle)/RemoveWhere(koşul)`, `Changed` olayı. İlk seçim dizin 1; Reverse ise son, ilk pencere ön planda değilse 0.
- `GridLayout.Compute(count, availW, availH, ...)` → `Columns, Rows, CardWidth, CardHeight, Gap, NeedsScroll`. `MoveRow` için aynı `Columns` değerini kullan.

## Input (`Geciver.Core.Input`)
`SwitcherInputMachine` — kanca iş parçacığından her tuş olayı için `Handle(new KeyEvent(vk, isDown))` çağrılır:
- `Swallow` true ise kanca `1` döndürür (tuşu yutar), değilse `CallNextHookEx`.
- `Action`: `Open` (geçişi aç; `Reverse`/`SameApp` bayraklarına bak), `Next`, `Previous`, `MoveUp`, `MoveDown`, `Commit` (seçileni etkinleştir ve kapat), `Cancel`, `CloseSelected`, `SearchBackspace`, `SearchChar` (`VirtualKey` → `ToUnicode` ile karakter, `session.AppendChar`), `None`.
- `Commit` Alt'ın BIRAKILMASI olayında gelir ve `Swallow=false`'tır (Alt bırakılması sisteme gider). `SuppressMenuActivation` true ise Alt'ın menü çubuğunu etkinleştirmesini engelle.
- Kancayı kuran iş parçacığı ağır iş yapmamalı: `Handle` sonucunu al, `Swallow`'u hemen döndür, `Action`'ı arayüz iş parçacığına kuyruğa at.
- Geçiş penceresi başka yolla kapanırsa (fare tıklaması, zaman aşımı) `machine.Reset(sessionId)`; numara `Open` sonucundaki `SessionId`'dir. Böylece bu arada açılmış yeni geçiş etkilenmez. Oturum kilidinde `ResetAll()`.
- Kanca her tuş basışından önce `SyncModifiers(...)` ile değiştirici tuşların gerçek durumunu verir; `Cancel` dönerse geçiş kapatılır.
- `Enabled=false` (tam ekran oyun vb.) iken hiçbir şey yutulmaz. `SameAppVirtualKey` varsayılan Oem3 (0xC0, "`"); Türkçe Q klavyede bu tuşun VK kodu farklı olabilir, ayarlanabilir yap ve MANUEL-TEST'te dene.
- `Open` geldiğinde pencere listesi boşsa arayüz geçişi açmaz ama `machine.Reset(sessionId)` çağırmalıdır.

## Settings (`Geciver.Core.Settings`)
`SwitcherSettings.Load(path)/Save(path)/Normalize()/ToOptions(...)`, `DefaultPath` = `%AppData%\Geciver\settings.json`. Alanlar: `ReplaceSystemAltTab, IncludeMinimized, AllMonitors, ShowThumbnails, DisableWhenFullscreen, Theme ("dark"|"light"|"system"), StartWithWindows, ExcludedProcesses`.

## Arayüz tarafının yazacakları
Win32 P/Invoke (EnumWindows, DWM, WinEvent kancası, klavye kancası, SetForegroundWindow, WM_CLOSE, SendInput), geçiş penceresi, tepsi, ayarlar penceresi, Windows ile başlat (HKCU Run), tam ekran algılama, oturum kilidi izleme, README/MANUEL-TEST ve Win32'ye özel testler.
