using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Geciver.App.Interop;
using Geciver.Core.Input;

namespace Geciver.App.Services;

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
                // İş parçacığının ileti kuyruğunu hazır et: Dispose() erken çağrılırsa PostThreadMessage(WM_QUIT) kaybolmasın.
                PeekMessage(out _, IntPtr.Zero, 0, 0, PmNoRemove);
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
            Name = "Geciver.KeyboardHook"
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
                var isDown = wParam == (IntPtr)NativeMethods.WM_KEYDOWN || wParam == (IntPtr)NativeMethods.WM_SYSKEYDOWN;
                var isUp = wParam == (IntPtr)NativeMethods.WM_KEYUP || wParam == (IntPtr)NativeMethods.WM_SYSKEYUP;
                if (!isDown && !isUp)
                {
                    return NativeMethods.CallNextHookEx(_hookHandle, nCode, wParam, lParam);
                }

                var kbd = Marshal.PtrToStructure<NativeMethods.KBDLLHOOKSTRUCT>(lParam);
                // Kendi enjekte ettiğimiz yapay tuş vuruşlarını yoksay
                if (kbd.dwExtraInfo == NativeMethods.GeciverSyntheticExtraInfo)
                {
                    return NativeMethods.CallNextHookEx(_hookHandle, nCode, wParam, lParam);
                }

                var vk = kbd.vkCode;
                if (isDown && !IsModifier(vk))
                {
                    var synced = _machine.SyncModifiers(
                        IsHeld(VirtualKeys.LMenu), IsHeld(VirtualKeys.RMenu), IsHeld(VirtualKeys.LShift), IsHeld(VirtualKeys.RShift),
                        IsHeld(VirtualKeys.LControl), IsHeld(VirtualKeys.RControl), IsHeld(VirtualKeys.LWin), IsHeld(VirtualKeys.RWin));
                    if (synced.Action != SwitcherAction.None) _onAction(synced);
                }

                var result = _machine.Handle(new KeyEvent(vk, isDown));

                // Alt bırakıldığında menü çubuğunun etkinleşmesini engellemek için sahte tuş darbesi
                if (result.SuppressMenuActivation)
                {
                    NativeMethods.keybd_event(NativeMethods.VK_NONAME, 0, 0, NativeMethods.GeciverSyntheticExtraInfo);
                    NativeMethods.keybd_event(NativeMethods.VK_NONAME, 0, NativeMethods.KEYEVENTF_KEYUP, NativeMethods.GeciverSyntheticExtraInfo);
                }

                if (result.Action != SwitcherAction.None)
                {
                    _onAction(result);
                }

                if (result.Swallow)
                {
                    // Çift güvenlik: Değiştirici tuşlar (Alt, Shift, Ctrl, Win) ASLA yutulmaz
                    if (IsModifier(vk))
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

    private static bool IsHeld(int vk) => (NativeMethods.GetAsyncKeyState(vk) & 0x8000) != 0;

    private static bool IsModifier(int vk) =>
        vk is VirtualKeys.Menu or VirtualKeys.LMenu or VirtualKeys.RMenu or
              VirtualKeys.Shift or VirtualKeys.LShift or VirtualKeys.RShift or
              VirtualKeys.Control or VirtualKeys.LControl or VirtualKeys.RControl or
              VirtualKeys.LWin or VirtualKeys.RWin;

    public static char? ConvertVkToChar(int vk)
    {
        try
        {
            // Alt/Ctrl bayraklarını sıfır tut: Alt+Tab sırasında Alt basılıyken ToUnicodeEx aksi halde 0 döndürür.
            var keyState = new byte[256];
            if ((NativeMethods.GetAsyncKeyState(NativeMethods.VK_SHIFT) & 0x8000) != 0)
            {
                keyState[NativeMethods.VK_SHIFT] = 0x80;
            }
            if ((NativeMethods.GetKeyState(NativeMethods.VK_CAPITAL) & 0x0001) != 0)
            {
                keyState[NativeMethods.VK_CAPITAL] = 0x01;
            }

            var fg = NativeMethods.GetForegroundWindow();
            var fgThread = fg != IntPtr.Zero ? NativeMethods.GetWindowThreadProcessId(fg, out _) : 0;
            var hkl = NativeMethods.GetKeyboardLayout(fgThread);
            if (hkl == IntPtr.Zero) hkl = NativeMethods.GetKeyboardLayout(0);

            var sb = new StringBuilder(4);
            var scanCode = NativeMethods.MapVirtualKeyEx((uint)vk, 0, hkl);
            // 0x04 = ölü tuş (dead key) durumunu bozma (Windows 10 1607+)
            var ret = NativeMethods.ToUnicodeEx((uint)vk, scanCode, keyState, sb, sb.Capacity, 0x04, hkl);
            if (ret > 0 && sb.Length > 0 && !char.IsControl(sb[0]))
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

    private const uint PmNoRemove = 0x0000;

    [DllImport("user32.dll")]
    private static extern int GetMessage(out MSG lpMsg, IntPtr hWnd, uint min, uint max);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PeekMessage(out MSG lpMsg, IntPtr hWnd, uint min, uint max, uint wRemoveMsg);

    [DllImport("user32.dll")]
    private static extern bool TranslateMessage(ref MSG lpMsg);

    [DllImport("user32.dll")]
    private static extern IntPtr DispatchMessage(ref MSG lpMsg);

    [DllImport("user32.dll")]
    private static extern bool PostThreadMessage(uint idThread, uint msg, IntPtr wParam, IntPtr lParam);

    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();
}
