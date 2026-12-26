using System.Windows.Threading;
using Geciver.App.Interop;
using Geciver.Core.Windows;

namespace Geciver.App.Services;

public sealed class ForegroundTracker : IDisposable
{
    private readonly MruTracker _mru;
    private readonly Dispatcher _dispatcher;
    private readonly NativeMethods.WinEventDelegate _proc;
    private IntPtr _hook;
    private bool _disposed;

    /// <summary>Ön plan değiştiğinde (hook iş parçacığında) çağrılır; ağır işi kendisi arka plana almalıdır.</summary>
    public Action<IntPtr>? Activated { get; set; }

    public ForegroundTracker(MruTracker mru, Dispatcher? dispatcher = null)
    {
        _mru = mru ?? throw new ArgumentNullException(nameof(mru));
        _dispatcher = dispatcher ?? Dispatcher.CurrentDispatcher;
        _proc = OnForegroundChanged;
        Start();
    }

    private void Start()
    {
        _hook = NativeMethods.SetWinEventHook(
            NativeMethods.EVENT_SYSTEM_FOREGROUND,
            NativeMethods.EVENT_SYSTEM_FOREGROUND,
            IntPtr.Zero,
            _proc,
            0,
            0,
            NativeMethods.WINEVENT_OUTOFCONTEXT | NativeMethods.WINEVENT_SKIPOWNPROCESS);
    }

    private void OnForegroundChanged(IntPtr hWinEventHook, uint eventType, IntPtr hwnd, int idObject, int idChild, uint dwEventThread, uint dwmsEventTime)
    {
        if (hwnd == IntPtr.Zero) return;

        try { Activated?.Invoke(hwnd); } catch { }

        // UI iş parçacığında MRU kaydı güncelle
        if (_dispatcher.CheckAccess())
        {
            Record(_mru, hwnd);
        }
        else
        {
            _dispatcher.BeginInvoke(DispatcherPriority.Normal, () =>
            {
                Record(_mru, hwnd);
            });
        }
    }

    /// <summary>
    /// Pencereyi en son kullanılan olarak kaydeder. İletişim kutusu öndeyse listede sahibi görünür; o da öne alınır.
    /// </summary>
    public static void Record(MruTracker mru, IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return;
        mru.RecordActivation(RootOwner(hwnd).ToInt64());
        mru.RecordActivation(hwnd.ToInt64());
    }

    /// <summary>Verilen liste öğesi ön plandaki pencere mi (veya öndeki iletişim kutusunun sahibi mi)?</summary>
    public static bool IsCurrent(WindowInfo window, IntPtr foreground) =>
        foreground != IntPtr.Zero &&
        (window.Handle == foreground.ToInt64() ||
         window.Handle == RootOwner(foreground).ToInt64());

    // GetAncestor(GA_ROOTOWNER) yalnız WS_POPUP pencerelerde sahibi bulur (WPF kutuları popup değildir); zinciri kendimiz izleriz.
    private static IntPtr RootOwner(IntPtr hwnd)
    {
        for (var i = 0; i < 32; i++)
        {
            var owner = NativeMethods.GetWindow(hwnd, NativeMethods.GW_OWNER);
            if (owner == IntPtr.Zero) break;
            hwnd = owner;
        }
        return hwnd;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        if (_hook != IntPtr.Zero)
        {
            NativeMethods.UnhookWinEvent(_hook);
            _hook = IntPtr.Zero;
        }
    }
}
