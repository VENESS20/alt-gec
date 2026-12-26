using System.Runtime.InteropServices;
using System.Text;

namespace Geciver.App.Services;

/// <summary>
/// Hızlı süreç/pencere yardımcıları. <c>Process.GetProcessById(...).ProcessName</c> Windows'ta tüm süreç listesini
/// tarar (yavaş); bunun yerine tek bir OpenProcess + QueryFullProcessImageName çağrısı kullanılır.
/// <c>SendMessage</c> yanıt vermeyen pencerede sonsuza kadar bekler; burada kısa zaman aşımı vardır.
/// </summary>
internal static class ProcessNative
{
    private const uint ProcessQueryLimitedInformation = 0x1000;
    private const uint SmtoAbortIfHung = 0x0002;

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr OpenProcess(uint desiredAccess, [MarshalAs(UnmanagedType.Bool)] bool inheritHandle, int processId);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CloseHandle(IntPtr handle);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool QueryFullProcessImageName(IntPtr process, uint flags, StringBuilder exeName, ref int size);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SendMessageTimeout(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam, uint flags, uint timeoutMs, out IntPtr result);

    /// <summary>Sürecin exe tam yolu; erişilemiyorsa null.</summary>
    public static string? GetImagePath(int pid)
    {
        if (pid <= 0) return null;
        var handle = OpenProcess(ProcessQueryLimitedInformation, false, pid);
        if (handle == IntPtr.Zero) return null;
        try
        {
            var capacity = 1024;
            var sb = new StringBuilder(capacity);
            return QueryFullProcessImageName(handle, 0, sb, ref capacity) ? sb.ToString() : null;
        }
        finally
        {
            CloseHandle(handle);
        }
    }

    /// <summary>SendMessage'ın 100 ms zaman aşımlı, donmuş pencereyi bekleyip kilitlenmeyen hali. Başarısızsa IntPtr.Zero.</summary>
    public static IntPtr SendMessageSafe(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
    {
        var ok = SendMessageTimeout(hWnd, msg, wParam, lParam, SmtoAbortIfHung, 100, out var result);
        return ok == IntPtr.Zero ? IntPtr.Zero : result;
    }
}
