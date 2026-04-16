using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace ScreenRecorder.Services;

/// <summary>
/// Registers global hotkeys using Win32 RegisterHotKey.
/// Hotkeys work even when the application is not in the foreground.
/// </summary>
public sealed class HotkeyService : IDisposable
{
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    const int WM_HOTKEY = 0x0312;
    const uint MOD_NONE = 0x0000;
    const uint MOD_ALT  = 0x0001;

    // Virtual key codes
    const uint VK_F9  = 0x78;
    const uint VK_F10 = 0x79;

    private readonly IntPtr _hwnd;
    private HwndSource? _source;

    public event Action? StartStopPressed;
    public event Action? PauseResumePressed;

    public HotkeyService(Window owner)
    {
        _hwnd   = new WindowInteropHelper(owner).Handle;
        _source = HwndSource.FromHwnd(_hwnd);
        _source?.AddHook(HwndHook);

        // F9  = Start/Stop
        // F10 = Pause/Resume
        RegisterHotKey(_hwnd, 1, MOD_NONE, VK_F9);
        RegisterHotKey(_hwnd, 2, MOD_NONE, VK_F10);
    }

    private IntPtr HwndHook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WM_HOTKEY)
        {
            switch (wParam.ToInt32())
            {
                case 1: StartStopPressed?.Invoke();    handled = true; break;
                case 2: PauseResumePressed?.Invoke();  handled = true; break;
            }
        }
        return IntPtr.Zero;
    }

    public void Dispose()
    {
        UnregisterHotKey(_hwnd, 1);
        UnregisterHotKey(_hwnd, 2);
        _source?.RemoveHook(HwndHook);
    }
}
