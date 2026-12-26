using System.Runtime.InteropServices;
using System.Text;
using Geciver.App.Interop;
using Geciver.Core.Windows;

namespace Geciver.App.Services;

public static class FullscreenDetector
{
    private static readonly HashSet<string> IgnoredClasses = new(StringComparer.OrdinalIgnoreCase)
    {
        "Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd"
    };

    public static bool IsForegroundFullscreen()
    {
        var fg = NativeMethods.GetForegroundWindow();
        if (fg == IntPtr.Zero) return false;

        var classSb = new StringBuilder(256);
        NativeMethods.GetClassName(fg, classSb, 256);
        var className = classSb.ToString();

        if (IgnoredClasses.Contains(className)) return false;

        if (!NativeMethods.GetWindowRect(fg, out var rcWin)) return false;

        var hMon = NativeMethods.MonitorFromWindow(fg, NativeMethods.MONITOR_DEFAULTTONEAREST);
        var mi = new NativeMethods.MONITORINFO { cbSize = Marshal.SizeOf<NativeMethods.MONITORINFO>() };
        if (!NativeMethods.GetMonitorInfo(hMon, ref mi)) return false;

        var isCovering = rcWin.Left <= mi.rcMonitor.Left &&
                         rcWin.Top <= mi.rcMonitor.Top &&
                         rcWin.Right >= mi.rcMonitor.Right &&
                         rcWin.Bottom >= mi.rcMonitor.Bottom;

        var style = NativeMethods.GetWindowLongPtr(fg, NativeMethods.GWL_STYLE).ToInt64();
        var hasCaption = (style & NativeMethods.WS_CAPTION) == NativeMethods.WS_CAPTION;
        return FullscreenRule.IsFullscreen(isCovering, NativeMethods.IsZoomed(fg), hasCaption);
    }
}
