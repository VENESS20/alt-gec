using System.Diagnostics;
using System.Threading;
using System.Windows;
using AltGec.App.Services;
using AltGec.App.Views;
using AltGec.Core.Session;
using AltGec.Core.Settings;
using AltGec.Core.Windows;

namespace AltGec.App;

public partial class App : Application
{
    private Mutex? _instanceMutex;
    private SwitcherSettings? _settings;
    private MruTracker? _mru;
    private WindowService? _windowService;
    private ForegroundTracker? _foregroundTracker;
    private TrayIconManager? _trayManager;
    private SwitcherWindow? _switcherWindow;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Tek çalışan kopya güvencesi (Single Instance Mutex)
        const string mutexName = "AltGec_SingleInstance_Mutex";
        _instanceMutex = new Mutex(true, mutexName, out var isNewInstance);
        if (!isNewInstance)
        {
            MessageBox.Show("AltGeç zaten arka planda çalışıyor. Sistem tepsisindeki simgeyi kontrol edin.", "AltGeç", MessageBoxButton.OK, MessageBoxImage.Information);
            Shutdown();
            return;
        }

        // Ayarları yükle
        _settings = SwitcherSettings.Load(SwitcherSettings.DefaultPath);

        // Servisleri başlat
        _mru = new MruTracker(capacity: 512);
        _windowService = new WindowService();
        _foregroundTracker = new ForegroundTracker(_mru, Dispatcher);

        // İlk aktif pencereyi kaydet
        var currentForeground = Interop.NativeMethods.GetForegroundWindow();
        if (currentForeground != IntPtr.Zero)
        {
            _mru.RecordActivation(currentForeground.ToInt64());
        }

        // Geçiş penceresini oluştur
        _switcherWindow = new SwitcherWindow(_windowService, _settings);

        // Sistem tepsisi simgesini başlat
        _trayManager = new TrayIconManager(
            onShowSwitcher: () => ShowSwitcher(activateForKeyboard: true),
            onOpenSettings: OpenSettings,
            onExit: ExitApp);
    }

    public void ShowSwitcher(bool reverse = false, bool sameApp = false, bool activateForKeyboard = false)
    {
        if (_settings == null || _windowService == null || _mru == null || _switcherWindow == null) return;

        var ownPid = Environment.ProcessId;
        var options = _settings.ToOptions(ownPid);

        var windows = _windowService.EnumerateWindows(options, _mru);

        if (sameApp)
        {
            var foreground = Interop.NativeMethods.GetForegroundWindow();
            Interop.NativeMethods.GetWindowThreadProcessId(foreground, out var activePid);
            if (activePid != 0)
            {
                windows = WindowFilter.SameProcess(windows, activePid);
            }
        }

        if (windows.Count == 0) return;

        var session = new SwitcherSession(windows, reverse);
        _switcherWindow.ShowSession(session, activateForKeyboard);
    }

    private void OpenSettings()
    {
        MessageBox.Show("Ayarlar penceresi Kilometre Taşı 4 kapsamında etkinleştirilecektir.\n\nMevcut ayarlar: " + SwitcherSettings.DefaultPath, "AltGeç Ayarlar", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private void ExitApp()
    {
        _trayManager?.Dispose();
        _foregroundTracker?.Dispose();
        _switcherWindow?.Close();
        _instanceMutex?.ReleaseMutex();
        _instanceMutex?.Dispose();
        Shutdown();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _trayManager?.Dispose();
        _foregroundTracker?.Dispose();
        _instanceMutex?.ReleaseMutex();
        _instanceMutex?.Dispose();
        base.OnExit(e);
    }
}
