namespace Geciver.Core.Windows;

/// <summary>
/// Bir üst düzey pencerenin anlık görüntüsü. Handle = HWND (long). Arayüz katmanı Win32'den doldurur;
/// Core hiçbir Win32 çağrısı yapmaz.
/// </summary>
public sealed record WindowInfo(
    long Handle,
    string Title,
    string ProcessName,
    int ProcessId,
    string ClassName,
    bool IsVisible,
    bool IsMinimized,
    bool IsCloaked,
    bool IsToolWindow,
    bool IsAppWindow,
    bool HasOwner,
    int MonitorIndex = 0);

public sealed record SwitcherOptions
{
    public bool IncludeMinimized { get; init; } = true;
    public bool AllMonitors { get; init; } = true;
    /// <summary>AllMonitors false iken yalnız bu monitördeki pencereler listelenir.</summary>
    public int CurrentMonitorIndex { get; init; }
    /// <summary>Listelenmeyecek işlem adları (büyük/küçük harf ve ".exe" yok sayılır).</summary>
    public IReadOnlyCollection<string> ExcludedProcesses { get; init; } = Array.Empty<string>();
    /// <summary>Uygulamanın kendi işlem kimliği; 0 ise kontrol edilmez.</summary>
    public int OwnProcessId { get; init; }
}
