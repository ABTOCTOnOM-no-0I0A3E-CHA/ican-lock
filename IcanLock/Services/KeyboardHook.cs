using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace IcanLock.Services;

/// <summary>
/// Глобальный low-level keyboard hook. Глушит системные комбинации, которые
/// иначе позволяют юзеру свернуть наш kiosk и попасть в обычную винду:
/// Win, Alt+Tab, Ctrl+Esc, Alt+F4, Win+R, Win+E, F11, Print Screen.
///
/// Заметка: Ctrl+Alt+Del перехватить нельзя — это secure attention sequence.
/// От него защищаемся через GPO/политики, не код.
/// </summary>
public sealed class KeyboardHook : IDisposable
{
    private const int WH_KEYBOARD_LL = 13;
    private const int WM_KEYDOWN = 0x0100;
    private const int WM_SYSKEYDOWN = 0x0104;

    private readonly LowLevelKeyboardProc _proc;
    private IntPtr _hookId = IntPtr.Zero;
    private bool _enabled;

    public KeyboardHook()
    {
        _proc = HookCallback;
    }

    public void Enable()
    {
        if (_enabled) return;
        using var curProcess = Process.GetCurrentProcess();
        using var curModule = curProcess.MainModule!;
        _hookId = SetWindowsHookEx(WH_KEYBOARD_LL, _proc, GetModuleHandle(curModule.ModuleName), 0);
        _enabled = _hookId != IntPtr.Zero;
    }

    public void Disable()
    {
        if (!_enabled) return;
        UnhookWindowsHookEx(_hookId);
        _hookId = IntPtr.Zero;
        _enabled = false;
    }

    public void Dispose() => Disable();

    private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode < 0) return CallNextHookEx(_hookId, nCode, wParam, lParam);

        var msg = wParam.ToInt32();
        if (msg != WM_KEYDOWN && msg != WM_SYSKEYDOWN)
        {
            return CallNextHookEx(_hookId, nCode, wParam, lParam);
        }

        var data = Marshal.PtrToStructure<KBDLLHOOKSTRUCT>(lParam);
        var key = (Keys)data.vkCode;

        var ctrl = (Control.ModifierKeys & Keys.Control) != 0;
        var alt = (Control.ModifierKeys & Keys.Alt) != 0;
        var win = key == Keys.LWin || key == Keys.RWin;

        // Win, Win+любая
        if (win) return 1;
        if ((data.flags & 0x20) != 0)
        {
            // LLKHF_ALTDOWN — Alt-комбинации
            if (key == Keys.Tab) return 1;       // Alt+Tab
            if (key == Keys.Escape) return 1;    // Alt+Esc
            if (key == Keys.F4) return 1;        // Alt+F4
            if (key == Keys.Space) return 1;     // Alt+Space (системное меню окна)
        }

        if (ctrl && key == Keys.Escape) return 1;             // Ctrl+Esc → Start
        if (ctrl && alt && key == Keys.Tab) return 1;         // Ctrl+Alt+Tab
        if (ctrl && (key == Keys.LWin || key == Keys.RWin)) return 1;
        if (ctrl && alt && (key == Keys.Delete)) return 1;    // Ctrl+Alt+Del — система всё равно покажет, но попробуем

        if (key == Keys.LWin || key == Keys.RWin) return 1;
        if (key == Keys.Apps) return 1;                        // контекстное меню
        if (key == Keys.PrintScreen) return 1;                 // PrtSc
        if (key == Keys.F11) return 1;                         // некоторые приложения свернутся

        return CallNextHookEx(_hookId, nCode, wParam, lParam);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct KBDLLHOOKSTRUCT
    {
        public uint vkCode;
        public uint scanCode;
        public uint flags;
        public uint time;
        public IntPtr dwExtraInfo;
    }

    private delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelKeyboardProc lpfn, IntPtr hMod, uint dwThreadId);

    [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnhookWindowsHookEx(IntPtr hhk);

    [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern IntPtr GetModuleHandle(string lpModuleName);
}
