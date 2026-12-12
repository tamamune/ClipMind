using System.Windows.Interop;
using ClipMind2.Native;

namespace ClipMind2.Services;

/// <summary>
/// Win32 の RegisterHotKey を用いてグローバルホットキー（デフォルト: Alt + V）を監視するサービス。
/// </summary>
public class GlobalHotkeyService : IDisposable
{
    private const int HotkeyId = 9001;
    private HwndSource? _hwndSource;

    public event Action? HotkeyPressed;

    public void Start(uint modifiers, uint virtualKey)
    {
        if (_hwndSource != null) return;

        var parameters = new HwndSourceParameters("ClipMind2_GlobalHotkey")
        {
            Width = 0,
            Height = 0,
            WindowStyle = 0
        };
        _hwndSource = new HwndSource(parameters);
        _hwndSource.AddHook(WndProc);
        Win32Api.RegisterHotKey(_hwndSource.Handle, HotkeyId, modifiers | Win32Api.MOD_NOREPEAT, virtualKey);
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == Win32Api.WM_HOTKEY && wParam.ToInt32() == HotkeyId)
        {
            handled = true;
            HotkeyPressed?.Invoke();
        }
        return IntPtr.Zero;
    }

    public void Dispose()
    {
        if (_hwndSource != null)
        {
            Win32Api.UnregisterHotKey(_hwndSource.Handle, HotkeyId);
            _hwndSource.RemoveHook(WndProc);
            _hwndSource.Dispose();
            _hwndSource = null;
        }
    }
}
