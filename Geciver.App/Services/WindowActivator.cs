using Geciver.App.Interop;

namespace Geciver.App.Services;

public static class WindowActivator
{
    public static bool ActivateWindow(long hwnd)
    {
        if (hwnd == 0) return false;
        var target = (IntPtr)hwnd;
        if (!NativeMethods.IsWindow(target)) return false;

        if (NativeMethods.IsIconic(target))
        {
            NativeMethods.ShowWindowAsync(target, NativeMethods.SW_RESTORE);
        }

        // Windows SetForegroundWindow kısıtlamalarını aşmak için:
        // Mevcut ön plan penceresinin (ve farklıysa hedef pencerenin) girdi kuyruğuna kısa süreliğine bağlan.
        var currentThreadId = NativeMethods.GetCurrentThreadId();
        var foregroundHwnd = NativeMethods.GetForegroundWindow();
        var fgThreadId = foregroundHwnd != IntPtr.Zero ? NativeMethods.GetWindowThreadProcessId(foregroundHwnd, out _) : 0;
        var targetThreadId = NativeMethods.GetWindowThreadProcessId(target, out _);

        var attachedFg = false;
        var attachedTarget = false;
        // Donmuş pencerenin girdi kuyruğuna bağlanmak bizi de dondurur; onlara bağlanma.
        if (fgThreadId != 0 && fgThreadId != currentThreadId && !NativeMethods.IsHungAppWindow(foregroundHwnd))
        {
            attachedFg = NativeMethods.AttachThreadInput(currentThreadId, fgThreadId, true);
        }
        if (targetThreadId != 0 && targetThreadId != currentThreadId && targetThreadId != fgThreadId && !NativeMethods.IsHungAppWindow(target))
        {
            attachedTarget = NativeMethods.AttachThreadInput(currentThreadId, targetThreadId, true);
        }

        try
        {
            NativeMethods.BringWindowToTop(target);
            var success = NativeMethods.SetForegroundWindow(target);
            if (!success)
            {
                // Yedek: yapay Alt darbesiyle (kendi işaretçimizle, kancamızı tetiklemeden) foreground kilidini sıfırla.
                NativeMethods.keybd_event(NativeMethods.VK_MENU, 0, 0, NativeMethods.GeciverSyntheticExtraInfo);
                NativeMethods.keybd_event(NativeMethods.VK_MENU, 0, NativeMethods.KEYEVENTF_KEYUP, NativeMethods.GeciverSyntheticExtraInfo);
                NativeMethods.ShowWindowAsync(target, NativeMethods.SW_SHOW);
                NativeMethods.BringWindowToTop(target);
                success = NativeMethods.SetForegroundWindow(target);
            }
            return success;
        }
        finally
        {
            if (attachedTarget)
            {
                NativeMethods.AttachThreadInput(currentThreadId, targetThreadId, false);
            }
            if (attachedFg)
            {
                NativeMethods.AttachThreadInput(currentThreadId, fgThreadId, false);
            }
        }
    }

    public static void CloseWindow(long hwnd)
    {
        if (hwnd == 0) return;
        var target = (IntPtr)hwnd;
        if (!NativeMethods.IsWindow(target)) return;
        // Nazikçe WM_CLOSE gönderilir (işlem öldürülmez).
        NativeMethods.PostMessage(target, NativeMethods.WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
    }
}
