using System.Runtime.InteropServices;
using static PCPaws.Native;

namespace PCPaws;

internal sealed class KeyEvent
{
    public uint VkCode;
    public uint ScanCode;
    public bool IsDown;
    public long TimestampMs;
}

internal sealed class KeyboardHook : IDisposable
{
    private readonly HookProc _proc;
    private IntPtr _hook = IntPtr.Zero;
    private GCHandle _procHandle;

    public event Action<KeyEvent>? KeyReceived;

    // Set true to swallow all keyboard input while a challenge dialog is up.
    public volatile bool SuppressInput;

    public KeyboardHook()
    {
        _proc = Callback;
        _procHandle = GCHandle.Alloc(_proc);
    }

    public void Install()
    {
        var hMod = GetModuleHandleW(null);
        _hook = SetWindowsHookExW(WH_KEYBOARD_LL, _proc, hMod, 0);
        if (_hook == IntPtr.Zero)
            throw new InvalidOperationException(
                "SetWindowsHookExW failed: " + Marshal.GetLastWin32Error());
    }

    public void Uninstall()
    {
        if (_hook != IntPtr.Zero)
        {
            UnhookWindowsHookEx(_hook);
            _hook = IntPtr.Zero;
        }
    }

    public void Dispose()
    {
        Uninstall();
        if (_procHandle.IsAllocated) _procHandle.Free();
    }

    private IntPtr Callback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode < 0)
            return CallNextHookEx(IntPtr.Zero, nCode, wParam, lParam);

        var msg = (int)wParam;
        var isDown = msg == WM_KEYDOWN || msg == WM_SYSKEYDOWN;
        var isUp = msg == WM_KEYUP || msg == WM_SYSKEYUP;
        if (!isDown && !isUp)
            return CallNextHookEx(IntPtr.Zero, nCode, wParam, lParam);

        var data = Marshal.PtrToStructure<KBDLLHOOKSTRUCT>(lParam);

        try
        {
            KeyReceived?.Invoke(new KeyEvent
            {
                VkCode = data.vkCode,
                ScanCode = data.scanCode,
                IsDown = isDown,
                TimestampMs = Environment.TickCount64,
            });
        }
        catch { /* never let an exception escape the hook callback */ }

        if (SuppressInput)
            return (IntPtr)1;

        return CallNextHookEx(IntPtr.Zero, nCode, wParam, lParam);
    }
}
