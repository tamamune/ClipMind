using System.Drawing;
using System.Windows;
using ClipMind2.Native;
using ClipMind2.Services;
using ClipMind2.Views;
using Forms = System.Windows.Forms;
using WpfApplication = System.Windows.Application;

namespace ClipMind2;

/// <summary>
/// アプリケーションのエントリポイント。タスクトレイ常駐および各バックグラウンドサービスのライフサイクルを管理します。
/// </summary>
public partial class App : WpfApplication
{
    private Mutex? _mutex;
    private DatabaseService? _db;
    private SettingsService? _settings;
    private ClipboardMonitorService? _clipboardMonitor;
    private KeyboardHookService? _keyboardHook;
    private TextExpansionService? _textExpansion;
    private GlobalHotkeyService? _hotkeyService;
    private BannerNotificationService? _banner;
    private PopupWindow? _popupWindow;
    private SettingsWindow? _settingsWindow;
    private Forms.NotifyIcon? _notifyIcon;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _mutex = new Mutex(true, "ClipMind2_SingleInstance_Mutex", out bool createdNew);
        if (!createdNew)
        {
            Shutdown();
            return;
        }

        _db = new DatabaseService();
        _settings = new SettingsService();
        _banner = new BannerNotificationService();
        _clipboardMonitor = new ClipboardMonitorService(_db, _settings);
        _textExpansion = new TextExpansionService(_clipboardMonitor);
        _keyboardHook = new KeyboardHookService(_settings);
        _hotkeyService = new GlobalHotkeyService();

        _keyboardHook.TriggerMatched += (snippet, backspaceCount) =>
        {
            _textExpansion.ExpandSnippetAsync(snippet, backspaceCount);
        };

        _hotkeyService.HotkeyPressed += ShowPopup;

        _clipboardMonitor.Start();
        _keyboardHook.Start();
        _hotkeyService.Start(_settings.Settings.HotkeyModifiers, _settings.Settings.HotkeyKey);

        InitializeTrayIcon();
        _banner.Show("ClipMind2", "常駐を開始しました（Alt + V で履歴・スニペットを表示）");
    }

    private void InitializeTrayIcon()
    {
        _notifyIcon = new Forms.NotifyIcon
        {
            Icon = CreateTrayIcon(),
            Text = "ClipMind2 - クリップボード履歴 & テキスト展開",
            Visible = true
        };

        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add("履歴・スニペットを開く (Alt+V)", null, (_, _) => ShowPopup());
        menu.Items.Add("設定・スニペット管理", null, (_, _) => ShowSettings());
        menu.Items.Add(new Forms.ToolStripSeparator());

        var pauseClipItem = new Forms.ToolStripMenuItem("クリップボード監視を一時停止");
        pauseClipItem.Click += (_, _) =>
        {
            if (_clipboardMonitor == null) return;
            _clipboardMonitor.IsPaused = !_clipboardMonitor.IsPaused;
            pauseClipItem.Checked = _clipboardMonitor.IsPaused;
            _banner?.Show("ClipMind2",
                _clipboardMonitor.IsPaused ? "クリップボード監視を一時停止しました。" : "クリップボード監視を再開しました。",
                isWarning: _clipboardMonitor.IsPaused);
        };
        menu.Items.Add(pauseClipItem);

        var pauseExpItem = new Forms.ToolStripMenuItem("テキスト展開を一時停止");
        pauseExpItem.Click += (_, _) =>
        {
            if (_keyboardHook == null) return;
            _keyboardHook.IsPaused = !_keyboardHook.IsPaused;
            pauseExpItem.Checked = _keyboardHook.IsPaused;
            _banner?.Show("ClipMind2",
                _keyboardHook.IsPaused ? "テキスト展開を一時停止しました。" : "テキスト展開を再開しました。",
                isWarning: _keyboardHook.IsPaused);
        };
        menu.Items.Add(pauseExpItem);

        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add("終了", null, (_, _) => Shutdown());

        _notifyIcon.ContextMenuStrip = menu;
        _notifyIcon.DoubleClick += (_, _) => ShowPopup();
    }

    private void ShowPopup()
    {
        if (_db == null || _settings == null || _textExpansion == null) return;

        var targetHwnd = Win32Api.GetForegroundWindow();
        _popupWindow ??= new PopupWindow(_db, _settings, _textExpansion);
        _popupWindow.ShowAtCenter(targetHwnd);
    }

    private void ShowSettings()
    {
        if (_settings == null || _db == null || _banner == null) return;

        if (_settingsWindow == null || !_settingsWindow.IsLoaded)
        {
            _settingsWindow = new SettingsWindow(_settings, _db, _banner);
            _settingsWindow.Show();
        }
        else
        {
            _settingsWindow.Activate();
        }
    }

    private static Icon CreateTrayIcon()
    {
        using var bmp = new Bitmap(16, 16);
        using var g = Graphics.FromImage(bmp);
        g.Clear(Color.FromArgb(30, 30, 46));
        using var brush = new SolidBrush(Color.FromArgb(137, 180, 250));
        g.FillRectangle(brush, 3, 2, 10, 12);
        using var innerBrush = new SolidBrush(Color.FromArgb(30, 30, 46));
        g.FillRectangle(innerBrush, 5, 5, 6, 7);
        return Icon.FromHandle(bmp.GetHicon());
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _notifyIcon?.Dispose();
        _hotkeyService?.Dispose();
        _keyboardHook?.Dispose();
        _clipboardMonitor?.Dispose();
        _db?.Dispose();
        _mutex?.ReleaseMutex();
        _mutex?.Dispose();
        base.OnExit(e);
    }
}
