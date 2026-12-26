namespace Geciver.Core.Windows;

public static class WindowFilter
{
    private static readonly HashSet<string> ShellClasses = new(StringComparer.OrdinalIgnoreCase)
    {
        "Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd",
    };

    /// <summary>
    /// Klasik Alt-Tab kuralı: görünür, gizlenmemiş (cloaked değil), başlığı olan; araç penceresi veya sahipli pencere
    /// değil (APPWINDOW stili varsa istisna); kabuk pencereleri ve kendi/dışlanan işlemler hariç.
    /// </summary>
    public static bool ShouldList(WindowInfo w, SwitcherOptions options)
    {
        if (!w.IsVisible || w.IsCloaked) return false;
        if (string.IsNullOrWhiteSpace(w.Title)) return false;
        if (options.OwnProcessId != 0 && w.ProcessId == options.OwnProcessId) return false;
        if (ShellClasses.Contains(w.ClassName)) return false;
        if (IsExcluded(w.ProcessName, options.ExcludedProcesses)) return false;
        if (!(w.IsAppWindow || (!w.IsToolWindow && !w.HasOwner))) return false;
        if (!options.IncludeMinimized && w.IsMinimized) return false;
        if (!options.AllMonitors && w.MonitorIndex != options.CurrentMonitorIndex) return false;
        return true;
    }

    public static IReadOnlyList<WindowInfo> Filter(IEnumerable<WindowInfo> windows, SwitcherOptions options) =>
        windows.Where(w => ShouldList(w, options)).ToList();

    /// <summary>Aynı işleme ait pencereler (Alt+` "aynı uygulamanın pencereleri" kipi). Sıra korunur.</summary>
    public static IReadOnlyList<WindowInfo> SameProcess(IEnumerable<WindowInfo> windows, int processId) =>
        windows.Where(w => w.ProcessId == processId).ToList();

    public static string StripExe(string processName) =>
        processName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? processName[..^4] : processName;

    private static bool IsExcluded(string processName, IReadOnlyCollection<string> excluded)
    {
        if (excluded.Count == 0) return false;
        var name = StripExe(processName.Trim());
        foreach (var e in excluded)
        {
            if (string.Equals(StripExe(e.Trim()), name, StringComparison.OrdinalIgnoreCase)) return true;
        }
        return false;
    }
}
