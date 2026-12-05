using System.Windows.Interop;
using FileBox.Interop;
using System.Runtime.InteropServices;

namespace FileBox.Services;

public sealed class HotkeyService : IHotkeyService
{
    private const int HotkeyId = 0x4642;
    private HwndSource? _source;
    private nint _windowHandle;
    private bool _registered;

    public bool IsRegistered => _registered;

    public int LastWin32Error { get; private set; }

    public event EventHandler? ToggleRequested;

    public bool Register()
    {
        if (_registered)
        {
            return true;
        }

        var parameters = new HwndSourceParameters("FileBox.Hotkey")
        {
            Width = 0,
            Height = 0,
            WindowStyle = 0,
            ExtendedWindowStyle = unchecked((int)NativeMethods.WsExToolWindow),
            PositionX = -10000,
            PositionY = -10000
        };

        _source = new HwndSource(parameters);
        _windowHandle = _source.Handle;
        _source.AddHook(WndProc);
        _registered = NativeMethods.RegisterHotKey(
            _windowHandle,
            HotkeyId,
            NativeMethods.ModControl | NativeMethods.ModAlt | NativeMethods.ModNoRepeat,
            NativeMethods.VkSpace);

        if (!_registered)
        {
            LastWin32Error = Marshal.GetLastWin32Error();
            _source.RemoveHook(WndProc);
            _source.Dispose();
            _source = null;
            _windowHandle = nint.Zero;
        }

        return _registered;
    }

    public void Dispose()
    {
        if (_registered && _windowHandle != nint.Zero)
        {
            _ = NativeMethods.UnregisterHotKey(_windowHandle, HotkeyId);
            _registered = false;
        }

        if (_source is not null)
        {
            _source.RemoveHook(WndProc);
            _source.Dispose();
            _source = null;
        }

        _windowHandle = nint.Zero;
    }

    private nint WndProc(
        nint hwnd,
        int message,
        nint wParam,
        nint lParam,
        ref bool handled)
    {
        if (message == NativeMethods.WmHotkey &&
            wParam.ToInt64() == HotkeyId)
        {
            handled = true;
            ToggleRequested?.Invoke(this, EventArgs.Empty);
        }

        return nint.Zero;
    }
}
