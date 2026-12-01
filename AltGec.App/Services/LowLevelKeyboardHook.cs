using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using AltGec.App.Interop;
using AltGec.Core.Input;

namespace AltGec.App.Services;

public sealed class LowLevelKeyboardHook : IDisposable
{
    private readonly SwitcherInputMachine _machine;
    private readonly Action<InputResult> _onAction;
    private readonly NativeMethods.HookProc _hookProc;
    private IntPtr _hookHandle;
    private bool _disposed;
    private Thread? _thread;
    private uint _threadId;

    public LowLevelKeyboardHook(SwitcherInputMachine machine, Action<InputResult> onAction)
    {
        _machine = machine ?? throw new ArgumentNullException(nameof(machine));
        _onAction = onAction ?? throw new ArgumentNullException(nameof(onAction));

        _hookProc = HookCallback;
        InstallHook();
    }

    // Kanca ayrı bir iş parçacığında çalışır: arayüz meşgulken (pencere kurulurken vb.) sistem klavye girişi gecikmez/takılmaz.
    private void InstallHook()
    {
        using var ready = new ManualResetEventSlim(false);
        _thread = new Thread(() =>
        {
            try
            {
                _threadId = GetCurrentThreadId();
                using var curProcess = Process.GetCurrentProcess();
                using var curModule = curProcess.MainModule;
                var hMod = NativeMethods.GetModuleHandle(curModule?.ModuleName);
                _hookHandle = NativeMethods.SetWindowsHookEx(NativeMethods.WH_KEYBOARD_LL, _hookProc, hMod, 0);
            }
            catch
            {
                // kurulamazsa Alt+Tab sistemde kalır
            }
            finally
            {
                ready.Set();
            }

            if (_hookHandle == IntPtr.Zero) return;

            while (GetMessage(out var msg, IntPtr.Zero, 0, 0) > 0)
            {
                TranslateMessage(ref msg);
                DispatchMessage(ref msg);
            }

            NativeMethods.UnhookWindowsHookEx(_hookHandle);
            _hookHandle = IntPtr.Zero;
        })
        {
            IsBackground = true,
            Name = "AltGec.KeyboardHook"
        };
        _thread.SetApartmentState(ApartmentState.STA);
        _thread.Start();
        ready.Wait(2000);
    }

    private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0)
        {
            try
            {
                var kbd = Marshal.PtrToStructure<NativeMethods.KBDLLHOOKSTRUCT>(lParam);
                var vk = kbd.vkCode;
                var isDown = (wParam == (IntPtr)NativeMethods.WM_KEYDOWN || wParam == (IntPtr)NativeMethods.WM_SYSKEYDOWN);

                var result = _machine.Handle(new KeyEvent(vk, isDown));

                // Alt bırakıldığında menü çubuğunun etkinleşmesini engellemek için sahte tuş darbesi
                if (result.SuppressMenuActivation)
                {
                    NativeMethods.keybd_event(NativeMethods.VK_NONAME, 0, 0, UIntPtr.Zero);
                    NativeMethods.keybd_event(NativeMethods.VK_NONAME, 0, NativeMethods.KEYEVENTF_KEYUP, UIntPtr.Zero);
                }

                if (result.Action != SwitcherAction.None)
                {
                    _onAction(result);
                }

                if (result.Swallow)
                {
                    // Çift güvenlik: Değiştirici tuşlar (Alt, Shift, Ctrl, Win) ASLA yutulmaz
                    if (vk is VirtualKeys.Menu or VirtualKeys.LMenu or VirtualKeys.RMenu or
                              VirtualKeys.Shift or VirtualKeys.LShift or VirtualKeys.RShift or
                              VirtualKeys.Control or VirtualKeys.LControl or VirtualKeys.RControl or
                              VirtualKeys.LWin or VirtualKeys.RWin)
                    {
                        return NativeMethods.CallNextHookEx(_hookHandle, nCode, wParam, lParam);
                    }

                    return (IntPtr)1;
                }
            }
            catch
            {
                // Kanca içinde hiçbir hata fırlatılmaz; tuş her zaman sisteme geçirilir
            }
        }

        return NativeMethods.CallNextHookEx(_hookHandle, nCode, wParam, lParam);
    }

    public static char? ConvertVkToChar(int vk)
    {
        try
        {
            var keyState = new byte[256];
            if (!NativeMethods.GetKeyboardState(keyState)) return null;

            var sb = new StringBuilder(4);
            var scanCode = NativeMethods.MapVirtualKey((uint)vk, 0);
            var ret = NativeMethods.ToUnicode((uint)vk, scanCode, keyState, sb, sb.Capacity, 0);
            if (ret > 0 && sb.Length > 0)
            {
                return sb[0];
            }
        }
        catch
        {
            // yut
        }
        return null;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        if (_threadId != 0)
        {
            PostThreadMessage(_threadId, 0x0012 /* WM_QUIT */, IntPtr.Zero, IntPtr.Zero);
            _thread?.Join(1000);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MSG
    {
        public IntPtr hwnd;
        public uint message;
        public IntPtr wParam;
        public IntPtr lParam;
        public uint time;
        public int ptX;
        public int ptY;
    }

    [DllImport("user32.dll")]
    private static extern int GetMessage(out MSG lpMsg, IntPtr hWnd, uint min, uint max);

    [DllImport("user32.dll")]
    private static extern bool TranslateMessage(ref MSG lpMsg);

    [DllImport("user32.dll")]
    private static extern IntPtr DispatchMessage(ref MSG lpMsg);

    [DllImport("user32.dll")]
    private static extern bool PostThreadMessage(uint idThread, uint msg, IntPtr wParam, IntPtr lParam);

    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();
}
