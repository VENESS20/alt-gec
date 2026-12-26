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
            _mru.RecordActivation(hwnd.ToInt64());
        }
        else
        {
            _dispatcher.BeginInvoke(DispatcherPriority.Normal, () =>
            {
                _mru.RecordActivation(hwnd.ToInt64());
            });
        }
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
