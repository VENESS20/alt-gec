using System.Diagnostics;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using Microsoft.Win32;
using Geciver.App.Services;
using Geciver.App.Views;
using Geciver.Core.Input;
using Geciver.Core.Session;
using Geciver.Core.Settings;
using Geciver.Core.Windows;

namespace Geciver.App;

public partial class App : Application
{
    private Mutex? _instanceMutex;
    private bool _ownsInstanceMutex;
    private SwitcherSettings? _settings;
    private MruTracker? _mru;
    private WindowService? _windowService;
    private ForegroundTracker? _foregroundTracker;
    private TrayIconManager? _trayManager;
    private SwitcherWindow? _switcherWindow;
    private SettingsWindow? _settingsWindow;
    private SwitcherInputMachine? _inputMachine;
    private LowLevelKeyboardHook? _keyboardHook;
    private DispatcherTimer? _inactivityTimer;
    private int _inactivitySeconds;
    private int _openSessionId;
    private bool _isSafeMode;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // --guvenli parametresi denetimi
        _isSafeMode = e.Args.Any(a => string.Equals(a, "--guvenli", StringComparison.OrdinalIgnoreCase));

        // Tek çalışan kopya güvencesi (Single Instance Mutex)
        const string mutexName = "Geciver_SingleInstance_Mutex";
        _instanceMutex = new Mutex(true, mutexName, out var isNewInstance);
        _ownsInstanceMutex = isNewInstance;
        if (!isNewInstance)
        {
            MessageBox.Show("Geçiver zaten arka planda çalışıyor. Sistem tepsisindeki simgeyi kontrol edin.", "Geçiver", MessageBoxButton.OK, MessageBoxImage.Information);
            Shutdown();
            return;
        }

        // Ayarları yükle
        SwitcherSettings.ImportLegacy(SwitcherSettings.LegacyPath, SwitcherSettings.DefaultPath);
        if (!_isSafeMode) AutoStartHelper.MigrateLegacy();
        _settings = SwitcherSettings.Load(SwitcherSettings.DefaultPath);
        OrtakTema.Tema.Kur(this, vurguAcik: "#1F6FB2", vurguKoyu: "#59B4EA", OrtakTema.Tema.Coz(_settings.Theme));

        // Servisleri başlat
        _mru = new MruTracker(capacity: 512);
        _windowService = new WindowService();
        _foregroundTracker = new ForegroundTracker(_mru, Dispatcher);
        var warmService = _windowService;
        _foregroundTracker.Activated = hwnd => Task.Run(() => warmService.WarmIcon(hwnd));
        var warmOptions = _settings.ToOptions(Environment.ProcessId);
        Task.Run(() => warmService.WarmAllIcons(warmOptions));

        // İlk aktif pencereyi kaydet
        var currentForeground = Interop.NativeMethods.GetForegroundWindow();
        ForegroundTracker.Record(_mru, currentForeground);

        // Giriş durum makinesini kur
        _inputMachine = new SwitcherInputMachine
        {
            Enabled = !_isSafeMode && _settings.ReplaceSystemAltTab,
            // Tam ekran oyunda tuşu yutma: Windows'un kendi Alt+Tab'ı çalışsın
            OpenGate = () => !(_settings?.DisableWhenFullscreen == true && FullscreenDetector.IsForegroundFullscreen())
        };

        // Geçiş penceresini oluştur
        _switcherWindow = new SwitcherWindow(_windowService, _settings);
        _switcherWindow.SessionClosed += () =>
        {
            _inputMachine?.Reset(_openSessionId);
            _inactivitySeconds = 0;
        };

        // Düşük seviyeli klavye kancasını kur (--guvenli kipinde kanca kurulmaz)
        if (!_isSafeMode && _settings.ReplaceSystemAltTab)
        {
            _keyboardHook = new LowLevelKeyboardHook(_inputMachine, OnHookAction);
        }

        // 60 saniye hareketsizlik zaman aşımı koruması
        _inactivityTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(1)
        };
        _inactivityTimer.Tick += OnInactivityTick;
        // Zamanlayıcı yalnız geçiş penceresi açıkken çalışır (boşta saniyede bir uyanmasın).

        // Oturum kilitlenme/açılma izleyicisi
        SystemEvents.SessionSwitch += OnSessionSwitch;

        // Sistem tepsisi simgesini başlat
        _trayManager = new TrayIconManager(
            onShowSwitcher: () => ShowSwitcher(activateForKeyboard: true),
            onToggleReplaceAltTab: OnToggleReplaceAltTab,
            onOpenSettings: OpenSettings,
            onExit: ExitApp,
            replaceAltTabEnabled: _settings.ReplaceSystemAltTab,
            isSafeMode: _isSafeMode);
    }

    private void OnHookAction(InputResult result)
    {
        // Kanca geri çağrısını UI iş parçacığına hızlıca aktar
        Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
        {
            HandleInputResult(result);
        });
    }

    private void HandleInputResult(InputResult result)
    {
        _inactivitySeconds = 0;

        // Tam ekranda devre dışı bırakma kontrolü
        if (result.Action == SwitcherAction.Open && _settings?.DisableWhenFullscreen == true && FullscreenDetector.IsForegroundFullscreen())
        {
            _inputMachine?.Reset(result.SessionId);
            return;
        }

        switch (result.Action)
        {
            case SwitcherAction.Open:
                _openSessionId = result.SessionId;
                var opened = ShowSwitcher(reverse: result.Reverse, sameApp: result.SameApp, activateForKeyboard: false);
                if (!opened)
                {
                    _inputMachine?.Reset(result.SessionId);
                }
                break;
            case SwitcherAction.Next:
                _switcherWindow?.Next();
                break;
            case SwitcherAction.Previous:
                _switcherWindow?.Previous();
                break;
            case SwitcherAction.MoveUp:
                _switcherWindow?.MoveUp();
                break;
            case SwitcherAction.MoveDown:
                _switcherWindow?.MoveDown();
                break;
            case SwitcherAction.Commit:
                _switcherWindow?.CommitAndClose();
                break;
            case SwitcherAction.Cancel:
                if (_switcherWindow?.CancelOrClearSearch() == true)
                {
                    // Esc yalnızca aramayı temizledi; Alt hâlâ basılıysa kanca durum makinesini aktif tut,
                    // Alt bırakıldıysa pencereyi sahipsiz bırakma.
                    if (_inputMachine != null && !_inputMachine.TryReactivate())
                    {
                        _switcherWindow.CancelAndClose();
                    }
                }
                break;
            case SwitcherAction.CloseSelected:
                _switcherWindow?.CloseSelected();
                break;
            case SwitcherAction.SearchBackspace:
                _switcherWindow?.SearchBackspace();
                break;
            case SwitcherAction.SearchChar:
                var ch = LowLevelKeyboardHook.ConvertVkToChar(result.VirtualKey);
                if (ch.HasValue)
                {
                    _switcherWindow?.SearchChar(ch.Value);
                }
                break;
            case SwitcherAction.None:
                break;
        }
    }

    public bool ShowSwitcher(bool reverse = false, bool sameApp = false, bool activateForKeyboard = false)
    {
        if (_settings == null || _windowService == null || _mru == null || _switcherWindow == null) return false;

        var ownPid = Environment.ProcessId;
        var currentMonitorIndex = _settings.AllMonitors ? 0 : WindowService.GetActiveMonitorIndex();
        var options = _settings.ToOptions(ownPid, currentMonitorIndex);

        var foreground = Interop.NativeMethods.GetForegroundWindow();
        ForegroundTracker.Record(_mru, foreground);
        var windows = _windowService.EnumerateWindows(options, _mru);

        if (sameApp)
        {
            Interop.NativeMethods.GetWindowThreadProcessId(foreground, out var activePid);
            if (activePid == 0) return false;
            windows = WindowFilter.SameProcess(windows, activePid);
        }

        if (windows.Count == 0) return false;

        var session = new SwitcherSession(windows, reverse, ForegroundTracker.IsCurrent(windows[0], foreground));
        _inactivitySeconds = 0;
        _inactivityTimer?.Start();
        _switcherWindow.ShowSession(session, activateForKeyboard);
        return true;
    }

    private void OnInactivityTick(object? sender, EventArgs e)
    {
        if (_switcherWindow?.IsVisible == true)
        {
            _inactivitySeconds++;
            if (_inactivitySeconds >= 60)
            {
                _switcherWindow.CancelAndClose();
                _inactivitySeconds = 0;
            }
        }
        else
        {
            _inactivitySeconds = 0;
            _inactivityTimer?.Stop();
        }
    }

    private void OnSessionSwitch(object sender, SessionSwitchEventArgs e)
    {
        if (e.Reason is SessionSwitchReason.SessionLock or SessionSwitchReason.SessionUnlock)
        {
            // Kilit ekranında kaybolan tuş bırakma olaylarına karşı değiştiricileri hemen sıfırla
            _inputMachine?.ResetAll();
            Dispatcher.BeginInvoke(() =>
            {
                _switcherWindow?.CancelAndClose();
                _inputMachine?.ResetAll();
            });
        }
    }

    private void OpenSettings()
    {
        if (_settings == null) return;

        if (_settingsWindow != null && _settingsWindow.IsLoaded)
        {
            _settingsWindow.Activate();
            return;
        }

        _settingsWindow = new SettingsWindow(_settings, OnSettingsSaved, _windowService);
        _settingsWindow.Closed += (_, _) => _settingsWindow = null;
        _settingsWindow.Show();
    }

    private void OnSettingsSaved(SwitcherSettings updated)
    {
        _settings = updated;
        OrtakTema.Tema.Ayarla(OrtakTema.Tema.Coz(_settings.Theme));
        _switcherWindow?.UpdateSettings(_settings);
        ApplyHookState();
        _trayManager?.SetReplaceAltTabChecked(!_isSafeMode && _settings.ReplaceSystemAltTab);
    }

    private void OnToggleReplaceAltTab(bool enabled)
    {
        if (_isSafeMode || _settings == null) return;
        _settings.ReplaceSystemAltTab = enabled;
        try
        {
            _settings.Save(SwitcherSettings.DefaultPath);
        }
        catch
        {
            // yut
        }
        ApplyHookState();
    }

    private void ApplyHookState()
    {
        if (_settings == null) return;
        var shouldHook = !_isSafeMode && _settings.ReplaceSystemAltTab;
        if (_inputMachine != null)
        {
            _inputMachine.Enabled = shouldHook;
            if (!shouldHook) _inputMachine.ResetAll();
        }

        if (shouldHook)
        {
            _keyboardHook ??= new LowLevelKeyboardHook(_inputMachine!, OnHookAction);
        }
        else
        {
            _keyboardHook?.Dispose();
            _keyboardHook = null;
        }
    }

    private void ExitApp()
    {
        _trayManager?.Dispose();
        _keyboardHook?.Dispose();
        _foregroundTracker?.Dispose();
        SystemEvents.SessionSwitch -= OnSessionSwitch;
        _inactivityTimer?.Stop();
        _switcherWindow?.CloseForExit();
        ReleaseInstanceMutex();
        Shutdown();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _trayManager?.Dispose();
        _keyboardHook?.Dispose();
        _foregroundTracker?.Dispose();
        SystemEvents.SessionSwitch -= OnSessionSwitch;
        _inactivityTimer?.Stop();
        ReleaseInstanceMutex();
        base.OnExit(e);
    }

    /// <summary>
    /// Mutex'i yalnız sahibiysek bırakır ve bir kez serbest bırakır. (Önceden ikinci kopya ve çıkışta ReleaseMutex iki kez
    /// çağrılıp ApplicationException/ObjectDisposedException fırlatıyordu.)
    /// </summary>
    private void ReleaseInstanceMutex()
    {
        var mutex = _instanceMutex;
        _instanceMutex = null;
        if (mutex == null) return;

        try
        {
            if (_ownsInstanceMutex) mutex.ReleaseMutex();
        }
        catch
        {
            // çıkışta sessizce geç
        }
        finally
        {
            mutex.Dispose();
            _ownsInstanceMutex = false;
        }
    }
}
