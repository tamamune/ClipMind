using System.Windows.Interop;
using ClipMind2.Native;
using WpfClipboard = System.Windows.Clipboard;
using WpfDataFormats = System.Windows.DataFormats;

namespace ClipMind2.Services;

/// <summary>
/// Win32 の AddClipboardFormatListener を用いてテキストのコピーをリアルタイム監視するサービス。
/// </summary>
public class ClipboardMonitorService : IDisposable
{
    private const string ExcludeFormatName = "ExcludeClipboardContentFromMonitorProcessing";

    private readonly DatabaseService _db;
    private readonly SettingsService _settings;
    private HwndSource? _hwndSource;

    /// <summary>
    /// ユーザー操作による監視の一時停止状態。
    /// </summary>
    public bool IsPaused { get; set; }

    /// <summary>
    /// アプリ自身のテキスト展開や貼り付け操作中にクリップボード監視をミュートするためのフラグ。
    /// </summary>
    public bool IsInternalClipboardOperation { get; set; }

    public event Action? HistoryUpdated;

    public ClipboardMonitorService(DatabaseService db, SettingsService settings)
    {
        _db = db;
        _settings = settings;
    }

    /// <summary>
    /// 非表示のメッセージ受信用ウィンドウを作成し、クリップボード監視を開始します。
    /// </summary>
    public void Start()
    {
        if (_hwndSource != null) return;

        var parameters = new HwndSourceParameters("ClipMind2_ClipboardMonitor")
        {
            Width = 0,
            Height = 0,
            WindowStyle = 0
        };
        _hwndSource = new HwndSource(parameters);
        _hwndSource.AddHook(WndProc);
        Win32Api.AddClipboardFormatListener(_hwndSource.Handle);
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == Win32Api.WM_CLIPBOARDUPDATE)
        {
            handled = true;
            _ = HandleClipboardUpdateAsync();
        }
        return IntPtr.Zero;
    }

    private async Task HandleClipboardUpdateAsync()
    {
        if (IsPaused || IsInternalClipboardOperation) return;

        // 除外プロセス判定
        var foregroundHwnd = Win32Api.GetForegroundWindow();
        var sourceApp = Win32Api.GetProcessNameFromHwnd(foregroundHwnd);
        if (!string.IsNullOrEmpty(sourceApp) &&
            _settings.Settings.ClipboardExcludedProcesses.Any(p =>
                string.Equals(p, sourceApp, StringComparison.OrdinalIgnoreCase)))
        {
            return;
        }

        // 他のアプリがクリップボードをロックしている場合があるため最大3回リトライ
        string? text = null;
        for (int i = 0; i < 3; i++)
        {
            try
            {
                if (WpfClipboard.ContainsData(ExcludeFormatName))
                    return;

                if (WpfClipboard.ContainsText(System.Windows.TextDataFormat.UnicodeText))
                {
                    text = WpfClipboard.GetText(System.Windows.TextDataFormat.UnicodeText);
                }
                else if (WpfClipboard.ContainsText())
                {
                    text = WpfClipboard.GetText();
                }
                break;
            }
            catch
            {
                await Task.Delay(30);
            }
        }

        if (string.IsNullOrWhiteSpace(text)) return;

        _db.AddOrUpdate(text, sourceApp, _settings.Settings.MaxHistoryCount);
        HistoryUpdated?.Invoke();
    }

    public void Dispose()
    {
        if (_hwndSource != null)
        {
            Win32Api.RemoveClipboardFormatListener(_hwndSource.Handle);
            _hwndSource.RemoveHook(WndProc);
            _hwndSource.Dispose();
            _hwndSource = null;
        }
    }
}
