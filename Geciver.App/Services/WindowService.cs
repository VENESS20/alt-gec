using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Geciver.App.Interop;
using Geciver.Core.Windows;

namespace Geciver.App.Services;

public sealed class WindowService
{
    // Anahtar pencere + süreç: Windows süreç numaralarını yeniden kullanır, yalnız numarayla eski uygulamanın adı dönerdi.
    private readonly ConcurrentDictionary<(long Handle, int Pid), (string Name, string? Path)> _processCache = new();
    private readonly ConcurrentDictionary<string, ImageSource?> _iconCache = new(StringComparer.OrdinalIgnoreCase);

    public IReadOnlyList<WindowInfo> EnumerateWindows(SwitcherOptions options, MruTracker? mru = null)
    {
        var result = new List<WindowInfo>();

        NativeMethods.EnumWindows((hWnd, lParam) =>
        {
            var info = TryGetWindowInfo(hWnd);
            if (info != null && WindowFilter.ShouldList(info, options))
            {
                result.Add(info);
            }
            return true;
        }, IntPtr.Zero);

        if (mru != null)
        {
            // Yalnız gerçekten kapanmış pencereleri at. Süzülmüş listeyle budamak, o an gizli/başka monitördeki
            // pencerelerin sırasını unuttururdu.
            mru.Prune(mru.Order.Where(h => NativeMethods.IsWindow((IntPtr)h)).ToList());
            return mru.Sort(result);
        }

        return result;
    }

    public WindowInfo? TryGetWindowInfo(IntPtr hWnd)
    {
        if (hWnd == IntPtr.Zero) return null;

        // Alt-Tab kuralı (WindowFilter.ShouldList) görünmez veya başlıksız pencereleri zaten eler;
        // bunlar için süreç adı/sınıf/monitör sorgularına hiç girme (yüzlerce pencere var, çoğu görünmez).
        var isVisible = NativeMethods.IsWindowVisible(hWnd);
        if (!isVisible) return null;

        var titleLength = NativeMethods.GetWindowTextLength(hWnd);
        if (titleLength <= 0) return null;

        var isMinimized = NativeMethods.IsIconic(hWnd);

        NativeMethods.DwmGetWindowAttribute(hWnd, NativeMethods.DWMWA_CLOAKED, out int cloaked, sizeof(int));
        var isCloaked = cloaked != 0;

        var titleSb = new StringBuilder(titleLength + 1);
        NativeMethods.GetWindowText(hWnd, titleSb, titleSb.Capacity);
        var title = titleSb.ToString();

        var classSb = new StringBuilder(256);
        NativeMethods.GetClassName(hWnd, classSb, 256);
        var className = classSb.ToString();

        NativeMethods.GetWindowThreadProcessId(hWnd, out int pid);
        var processName = GetProcess(hWnd.ToInt64(), pid).Name;

        var exStyle = NativeMethods.GetWindowLongPtr(hWnd, NativeMethods.GWL_EXSTYLE).ToInt64();
        var isToolWindow = (exStyle & NativeMethods.WS_EX_TOOLWINDOW) != 0;
        var isAppWindow = (exStyle & NativeMethods.WS_EX_APPWINDOW) != 0;

        var owner = NativeMethods.GetWindow(hWnd, NativeMethods.GW_OWNER);
        var hasOwner = owner != IntPtr.Zero;

        var monitorIndex = GetMonitorIndex(hWnd);

        return new WindowInfo(
            Handle: hWnd.ToInt64(),
            Title: title,
            ProcessName: processName,
            ProcessId: pid,
            ClassName: className,
            IsVisible: isVisible,
            IsMinimized: isMinimized,
            IsCloaked: isCloaked,
            IsToolWindow: isToolWindow,
            IsAppWindow: isAppWindow,
            HasOwner: hasOwner,
            MonitorIndex: monitorIndex
        );
    }

    private (string Name, string? Path) GetProcess(long handle, int pid)
    {
        if (pid <= 0) return (string.Empty, null);
        if (_processCache.TryGetValue((handle, pid), out var cached))
        {
            return cached;
        }

        try
        {
            // Süreç tablosunu taramadan (Process.GetProcessById) tek sorguyla exe yolu ve adı.
            var path = ProcessNative.GetImagePath(pid);
            var name = string.IsNullOrEmpty(path) ? string.Empty : Path.GetFileNameWithoutExtension(path);
            if (_processCache.Count > 4096) _processCache.Clear();
            _processCache[(handle, pid)] = (name, path);
            return (name, path);
        }
        catch
        {
            return (string.Empty, null);
        }
    }

    private static int GetMonitorIndex(IntPtr hWnd)
    {
        var hMonitor = NativeMethods.MonitorFromWindow(hWnd, NativeMethods.MONITOR_DEFAULTTONEAREST);
        return EncodeMonitorHandle(hMonitor);
    }

    /// <summary>
    /// Etkin monitörün (ön plandaki uygulama penceresi veya fare imleci) <see cref="WindowInfo.MonitorIndex"/> ile
    /// uyumlu kimliğini döndürür. <see cref="SwitcherOptions.AllMonitors"/> false iken kullanılır.
    /// </summary>
    public static int GetActiveMonitorIndex()
    {
        var foregroundHwnd = NativeMethods.GetForegroundWindow();
        var hMonitor = IntPtr.Zero;

        if (foregroundHwnd != IntPtr.Zero && !IsShellWindow(foregroundHwnd))
        {
            hMonitor = NativeMethods.MonitorFromWindow(foregroundHwnd, NativeMethods.MONITOR_DEFAULTTONEAREST);
        }

        if (hMonitor == IntPtr.Zero)
        {
            NativeMethods.GetCursorPos(out var cursorPos);
            hMonitor = NativeMethods.MonitorFromPoint(cursorPos, NativeMethods.MONITOR_DEFAULTTONEAREST);
        }

        return EncodeMonitorHandle(hMonitor);
    }

    private static int EncodeMonitorHandle(IntPtr hMonitor) => (int)(hMonitor.ToInt64() & 0x7FFFFFFF);

    private static bool IsShellWindow(IntPtr hWnd)
    {
        var classSb = new StringBuilder(256);
        NativeMethods.GetClassName(hWnd, classSb, 256);
        var cls = classSb.ToString();
        return string.Equals(cls, "Progman", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(cls, "WorkerW", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(cls, "Shell_TrayWnd", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(cls, "Shell_SecondaryTrayWnd", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Simgeyi arka planda önceden çıkarıp önbelleğe koyar; geçiş penceresi açılırken beklenmez.</summary>
    public void WarmIcon(IntPtr hWnd)
    {
        try
        {
            var info = TryGetWindowInfo(hWnd);
            if (info != null) GetWindowIcon(info);
        }
        catch
        {
            // ısıtma en iyi çaba işidir
        }
    }

    public void WarmAllIcons(SwitcherOptions options)
    {
        try
        {
            foreach (var w in EnumerateWindows(options))
            {
                GetWindowIcon(w);
            }
        }
        catch
        {
            // ısıtma en iyi çaba işidir
        }
    }

    public ImageSource? GetWindowIcon(WindowInfo window)
    {
        var cacheKey = $"{window.ProcessName}_{window.ProcessId}_{window.Handle}";
        if (_iconCache.TryGetValue(cacheKey, out var cached))
        {
            return cached;
        }

        var icon = ExtractIcon(window);
        if (_iconCache.Count > 1024) _iconCache.Clear(); // her yeni pencere yeni anahtar üretir; sınırsız büyümesin
        _iconCache[cacheKey] = icon;
        return icon;
    }

    private ImageSource? ExtractIcon(WindowInfo window)
    {
        var hWnd = (IntPtr)window.Handle;

        // 1. WM_GETICON ile pencerenin kendi simgesi
        var hIcon = ProcessNative.SendMessageSafe(hWnd, NativeMethods.WM_GETICON, NativeMethods.ICON_BIG, IntPtr.Zero);
        if (hIcon == IntPtr.Zero)
        {
            hIcon = ProcessNative.SendMessageSafe(hWnd, NativeMethods.WM_GETICON, NativeMethods.ICON_SMALL2, IntPtr.Zero);
        }
        if (hIcon == IntPtr.Zero)
        {
            hIcon = ProcessNative.SendMessageSafe(hWnd, NativeMethods.WM_GETICON, NativeMethods.ICON_SMALL, IntPtr.Zero);
        }

        // 2. Class Long simgesi
        if (hIcon == IntPtr.Zero)
        {
            hIcon = NativeMethods.GetClassLongPtr(hWnd, NativeMethods.GCLP_HICON);
        }
        if (hIcon == IntPtr.Zero)
        {
            hIcon = NativeMethods.GetClassLongPtr(hWnd, NativeMethods.GCLP_HICONSM);
        }

        if (hIcon != IntPtr.Zero)
        {
            try
            {
                var src = Imaging.CreateBitmapSourceFromHIcon(
                    hIcon,
                    Int32Rect.Empty,
                    BitmapSizeOptions.FromEmptyOptions());
                src.Freeze();
                return src;
            }
            catch
            {
                // yut
            }
        }

        // 3. Dosya yolundan simge çıkar
        var exePath = GetProcess(window.Handle, window.ProcessId).Path;
        if (!string.IsNullOrEmpty(exePath) && File.Exists(exePath))
        {
            var key = "exe_" + exePath;
            if (_iconCache.TryGetValue(key, out var exeIcon))
            {
                return exeIcon;
            }

            IntPtr largeIcon = IntPtr.Zero;
            IntPtr smallIcon = IntPtr.Zero;
            try
            {
                _ = NativeMethods.ExtractIconEx(exePath, 0, out largeIcon, out smallIcon, 1);
                var chosen = largeIcon != IntPtr.Zero ? largeIcon : smallIcon;
                if (chosen != IntPtr.Zero)
                {
                    var src = Imaging.CreateBitmapSourceFromHIcon(
                        chosen,
                        Int32Rect.Empty,
                        BitmapSizeOptions.FromEmptyOptions());
                    src.Freeze();

                    _iconCache[key] = src;
                    return src;
                }
            }
            catch
            {
                // yut
            }
            finally
            {
                if (largeIcon != IntPtr.Zero) NativeMethods.DestroyIcon(largeIcon);
                if (smallIcon != IntPtr.Zero && smallIcon != largeIcon) NativeMethods.DestroyIcon(smallIcon);
            }
        }

        return null;
    }
}
