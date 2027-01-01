using System.ComponentModel;
using System.Runtime.InteropServices;

namespace Gmmk3FirmwareBuilder;

/// <summary>
/// Records the keyboard while the macro window is in front and the user has pressed "Record". Recorded keys do not reach
/// Windows, so that for example the Windows key or Alt + Tab can be recorded too. Nothing is stored except in the macro.
/// </summary>
public sealed class KeyRecorder : IDisposable
{
    [StructLayout(LayoutKind.Sequential)]
    private struct KeyInfo { public uint VirtualKey, ScanCode, Flags, Time; public IntPtr Extra; }

    private delegate IntPtr HookProcedure(int code, IntPtr message, ref KeyInfo info);

    [DllImport("user32.dll", SetLastError = true)] private static extern IntPtr SetWindowsHookExW(int kind, HookProcedure procedure, IntPtr module, uint thread);
    [DllImport("user32.dll")] private static extern bool UnhookWindowsHookEx(IntPtr hook);
    [DllImport("user32.dll")] private static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr message, ref KeyInfo info);
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr GetModuleHandleW(string? name);

    private const int LowLevelKeyboard = 13;
    private const uint Extended = 0x01, Released = 0x80;

    private readonly IntPtr _window;
    private readonly HookProcedure _procedure;      // must stay referenced while the hook is active
    private IntPtr _hook;

    public Recording Recording { get; } = new();
    public event Action? Changed;

    public KeyRecorder(IntPtr window)
    {
        _window = window;
        _procedure = OnKey;
        _hook = SetWindowsHookExW(LowLevelKeyboard, _procedure, GetModuleHandleW(null), 0);
        if (_hook == IntPtr.Zero) throw new Win32Exception();
    }

    private IntPtr OnKey(int code, IntPtr message, ref KeyInfo info)
    {
        if (code == 0)
        {
            string? key = KeyboardLayout.FromScanCode(info.ScanCode, (info.Flags & Extended) != 0);
            bool down = (info.Flags & Released) == 0;
            bool ours = down ? GetForegroundWindow() == _window : key != null && Recording.IsHeld(key);     // a key that was held before must be released in Windows
            if (key != null && ours)
            {
                if (Recording.Add(key, down, Environment.TickCount64)) Changed?.Invoke();
                return 1;
            }
            if (info.ScanCode == KeyboardLayout.FakeControl && GetForegroundWindow() == _window) return 1;  // Windows adds it to AltGr
        }
        return CallNextHookEx(_hook, code, message, ref info);
    }

    public void Dispose()
    {
        if (_hook != IntPtr.Zero) UnhookWindowsHookEx(_hook);
        _hook = IntPtr.Zero;
    }
}
