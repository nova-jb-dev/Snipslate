using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Windows.Interop;
using SnipSlate.Models;
using SnipSlate.Native;

namespace SnipSlate.Services;

public sealed class GlobalHotkeyService : IDisposable
{
    private const int PhotoHotkeyId = 9001;
    private const int VideoHotkeyId = 9002;

    private readonly HwndSource _hwndSource;
    private bool _disposed;

    public event Action? PhotoHotkeyPressed;
    public event Action? VideoHotkeyPressed;

    public GlobalHotkeyService()
    {
        var parameters = new HwndSourceParameters("SnipSlateHotkeySink")
        {
            Width = 0,
            Height = 0,
            WindowStyle = 0
        };
        _hwndSource = new HwndSource(parameters);
        _hwndSource.AddHook(WndProc);
    }

    public (bool PhotoOk, bool VideoOk) RegisterBindings(HotkeyBinding photo, HotkeyBinding video)
    {
        UnregisterAll();
        bool photoOk = RegisterSingle(PhotoHotkeyId, photo);
        bool videoOk = RegisterSingle(VideoHotkeyId, video);
        return (photoOk, videoOk);
    }

    public void UnregisterAll()
    {
        Win32Native.UnregisterHotKey(_hwndSource.Handle, PhotoHotkeyId);
        Win32Native.UnregisterHotKey(_hwndSource.Handle, VideoHotkeyId);
    }

    private bool RegisterSingle(int id, HotkeyBinding binding)
    {
        uint mods = Win32Native.MOD_NOREPEAT;
        if (binding.Ctrl) mods |= Win32Native.MOD_CONTROL;
        if (binding.Shift) mods |= Win32Native.MOD_SHIFT;
        if (binding.Alt) mods |= Win32Native.MOD_ALT;

        if (!Enum.TryParse<Keys>(binding.Key, true, out var key) || key == Keys.None)
        {
            return false;
        }

        return Win32Native.RegisterHotKey(_hwndSource.Handle, id, mods, (uint)key);
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == Win32Native.WM_HOTKEY)
        {
            int id = wParam.ToInt32();
            if (id == PhotoHotkeyId)
            {
                handled = true;
                PhotoHotkeyPressed?.Invoke();
            }
            else if (id == VideoHotkeyId)
            {
                handled = true;
                VideoHotkeyPressed?.Invoke();
            }
        }
        return IntPtr.Zero;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        UnregisterAll();
        _hwndSource.RemoveHook(WndProc);
        _hwndSource.Dispose();
    }
}
