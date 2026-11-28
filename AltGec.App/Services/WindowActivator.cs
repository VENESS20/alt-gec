using System.Diagnostics;
using AltGec.App.Interop;

namespace AltGec.App.Services;

public static class WindowActivator
{
    public static bool ActivateWindow(long hwnd)
    {
        if (hwnd == 0) return false;
        var target = (IntPtr)hwnd;

        if (NativeMethods.IsIconic(target))
        {
            NativeMethods.ShowWindowAsync(target, NativeMethods.SW_RESTORE);
        }

        // Windows SetForegroundWindow kısıtlamalarını aşmak için:
        // 1. Sahte Alt tuşu darbesi verilir (sistem foreground lock zaman aşımını sıfırlar).
        NativeMethods.keybd_event(NativeMethods.VK_MENU, 0, 0, UIntPtr.Zero);
        NativeMethods.keybd_event(NativeMethods.VK_MENU, 0, NativeMethods.KEYEVENTF_KEYUP, UIntPtr.Zero);

        // 2. Thread input bağlama
        var currentThreadId = NativeMethods.GetCurrentThreadId();
        var targetThreadId = NativeMethods.GetWindowThreadProcessId(target, out _);

        var attached = false;
        if (currentThreadId != targetThreadId && targetThreadId != 0)
        {
            attached = NativeMethods.AttachThreadInput(currentThreadId, targetThreadId, true);
        }

        try
        {
            NativeMethods.BringWindowToTop(target);
            var success = NativeMethods.SetForegroundWindow(target);
            if (!success)
            {
                NativeMethods.ShowWindow(target, NativeMethods.SW_SHOW);
                success = NativeMethods.SetForegroundWindow(target);
            }
            return success;
        }
        finally
        {
            if (attached)
            {
                NativeMethods.AttachThreadInput(currentThreadId, targetThreadId, false);
            }
        }
    }

    public static void CloseWindow(long hwnd)
    {
        if (hwnd == 0) return;
        var target = (IntPtr)hwnd;
        // Nazikçe WM_CLOSE gönderilir (işlem öldürülmez).
        NativeMethods.PostMessage(target, NativeMethods.WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
    }
}
