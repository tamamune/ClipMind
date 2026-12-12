using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using ClipMind2.Models;
using ClipMind2.Native;

namespace ClipMind2.Services;

/// <summary>
/// グローバル低レベルキーボードフック（WH_KEYBOARD_LL）を用いて入力バッファを監視し、スニペットトリガーを検知するサービス。
/// </summary>
public class KeyboardHookService : IDisposable
{
    private const int MaxBufferLength = 64;
    private static readonly TimeSpan BufferTimeout = TimeSpan.FromSeconds(3);

    private readonly SettingsService _settings;
    private readonly Win32Api.LowLevelKeyboardProc _hookProc;
    private IntPtr _hookId = IntPtr.Zero;

    private readonly StringBuilder _buffer = new();
    private DateTime _lastKeyTime = DateTime.MinValue;
    private IntPtr _lastForegroundHwnd = IntPtr.Zero;

    /// <summary>
    /// ユーザー操作によるテキスト展開の一時停止状態。
    /// </summary>
    public bool IsPaused { get; set; }

    /// <summary>
    /// トリガーが一致した際に発火するイベント（対象スニペット、削除すべき文字数）。
    /// </summary>
    public event Action<SnippetItem, int>? TriggerMatched;

    public KeyboardHookService(SettingsService settings)
    {
        _settings = settings;
        _hookProc = HookCallback;
    }

    public void Start()
    {
        if (_hookId != IntPtr.Zero) return;
        using var curProcess = Process.GetCurrentProcess();
        using var curModule = curProcess.MainModule;
        IntPtr moduleHandle = Win32Api.GetModuleHandle(curModule?.ModuleName);
        _hookId = Win32Api.SetWindowsHookEx(Win32Api.WH_KEYBOARD_LL, _hookProc, moduleHandle, 0);
    }

    private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0 && !IsPaused && (wParam == (IntPtr)Win32Api.WM_KEYDOWN || wParam == (IntPtr)Win32Api.WM_SYSKEYDOWN))
        {
            var hookStruct = Marshal.PtrToStructure<Win32Api.KBDLLHOOKSTRUCT>(lParam);

            // 自身が SendInput で送信した擬似キー入力は無視する（無限ループ防止）
            if ((hookStruct.flags & Win32Api.LLKHF_INJECTED) != 0)
            {
                return Win32Api.CallNextHookEx(_hookId, nCode, wParam, lParam);
            }

            ProcessKeyDown(hookStruct.vkCode, hookStruct.scanCode);
        }

        return Win32Api.CallNextHookEx(_hookId, nCode, wParam, lParam);
    }

    private void ProcessKeyDown(uint vkCode, uint scanCode)
    {
        var now = DateTime.UtcNow;
        var currentHwnd = Win32Api.GetForegroundWindow();

        // ウィンドウ切り替え、または3秒以上無入力ならバッファをリセット
        if (currentHwnd != _lastForegroundHwnd || (now - _lastKeyTime) > BufferTimeout)
        {
            _buffer.Clear();
            _lastForegroundHwnd = currentHwnd;
        }
        _lastKeyTime = now;

        // Ctrl / Alt が押されている場合はショートカット操作とみなしバッファをクリア
        if ((Win32Api.GetAsyncKeyState(Win32Api.VK_CONTROL) & 0x8000) != 0 ||
            (Win32Api.GetAsyncKeyState(Win32Api.VK_MENU) & 0x8000) != 0)
        {
            _buffer.Clear();
            return;
        }

        // Backspace は末尾1文字削除
        if (vkCode == Win32Api.VK_BACK)
        {
            if (_buffer.Length > 0) _buffer.Length--;
            return;
        }

        // ナビゲーション・確定系キーはバッファクリア（ただし Word モードの区切り判定を先に行う）
        bool isWordDelimiter = vkCode is Win32Api.VK_SPACE or Win32Api.VK_RETURN or Win32Api.VK_TAB;
        if (isWordDelimiter)
        {
            if (TryMatchWordTrigger(currentHwnd))
            {
                _buffer.Clear();
                return;
            }
            _buffer.Clear();
            return;
        }

        if (vkCode is Win32Api.VK_ESCAPE or Win32Api.VK_LEFT or Win32Api.VK_RIGHT
            or Win32Api.VK_UP or Win32Api.VK_DOWN or Win32Api.VK_HOME or Win32Api.VK_END)
        {
            _buffer.Clear();
            return;
        }

        // 文字へ変換してバッファへ追加
        string ch = Win32Api.VirtualKeyToUnicode(vkCode, scanCode);
        if (string.IsNullOrEmpty(ch) || char.IsControl(ch[0]))
        {
            return;
        }

        _buffer.Append(ch);
        if (_buffer.Length > MaxBufferLength)
        {
            _buffer.Remove(0, _buffer.Length - MaxBufferLength);
        }

        // Immediate モードのトリガー照合
        TryMatchImmediateTrigger(currentHwnd);
    }

    private bool IsExcludedApp(IntPtr hwnd)
    {
        if (_settings.Settings.ExpansionExcludedProcesses.Count == 0) return false;
        var procName = Win32Api.GetProcessNameFromHwnd(hwnd);
        return !string.IsNullOrEmpty(procName) &&
               _settings.Settings.ExpansionExcludedProcesses.Any(p =>
                   string.Equals(p, procName, StringComparison.OrdinalIgnoreCase));
    }

    private void TryMatchImmediateTrigger(IntPtr hwnd)
    {
        if (IsExcludedApp(hwnd)) return;
        string currentText = _buffer.ToString();

        foreach (var snippet in _settings.Snippets)
        {
            if (!snippet.IsEnabled || snippet.TriggerMode != TriggerMode.Immediate || string.IsNullOrEmpty(snippet.Trigger))
                continue;

            if (currentText.EndsWith(snippet.Trigger, StringComparison.Ordinal))
            {
                _buffer.Clear();
                TriggerMatched?.Invoke(snippet, snippet.Trigger.Length);
                return;
            }
        }
    }

    private bool TryMatchWordTrigger(IntPtr hwnd)
    {
        if (_buffer.Length == 0 || IsExcludedApp(hwnd)) return false;
        string currentText = _buffer.ToString();

        foreach (var snippet in _settings.Snippets)
        {
            if (!snippet.IsEnabled || snippet.TriggerMode != TriggerMode.Word || string.IsNullOrEmpty(snippet.Trigger))
                continue;

            if (string.Equals(currentText, snippet.Trigger, StringComparison.Ordinal))
            {
                // 区切り文字（Space/Enter/Tab）の分も1文字多く削除する
                TriggerMatched?.Invoke(snippet, snippet.Trigger.Length + 1);
                return true;
            }
        }
        return false;
    }

    public void Dispose()
    {
        if (_hookId != IntPtr.Zero)
        {
            Win32Api.UnhookWindowsHookEx(_hookId);
            _hookId = IntPtr.Zero;
        }
    }
}
