using System.Windows;
using System.Windows.Controls;
using ClipMind2.Models;
using ClipMind2.Services;
using WpfClipboard = System.Windows.Clipboard;
using OpenFileDialog = Microsoft.Win32.OpenFileDialog;
using SaveFileDialog = Microsoft.Win32.SaveFileDialog;

namespace ClipMind2.Views;

/// <summary>
/// スニペット管理およびアプリケーション設定を編集するウィンドウ。
/// </summary>
public partial class SettingsWindow : Window
{
    private readonly SettingsService _settings;
    private readonly DatabaseService _db;
    private readonly BannerNotificationService _banner;
    private SnippetItem? _currentSnippet;

    public SettingsWindow(SettingsService settings, DatabaseService db, BannerNotificationService banner)
    {
        InitializeComponent();
        _settings = settings;
        _db = db;
        _banner = banner;

        LoadSnippetList();
        LoadSettingsFields();
    }

    private void LoadSnippetList()
    {
        SnippetListBox.ItemsSource = null;
        SnippetListBox.ItemsSource = _settings.Snippets;
        if (_settings.Snippets.Count > 0 && SnippetListBox.SelectedIndex < 0)
        {
            SnippetListBox.SelectedIndex = 0;
        }
    }

    private void LoadSettingsFields()
    {
        MaxHistoryBox.Text = _settings.Settings.MaxHistoryCount.ToString();
        ClipboardExcludedBox.Text = string.Join(Environment.NewLine, _settings.Settings.ClipboardExcludedProcesses);
        ExpansionExcludedBox.Text = string.Join(Environment.NewLine, _settings.Settings.ExpansionExcludedProcesses);
    }

    private void SnippetListBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (SnippetListBox.SelectedItem is not SnippetItem item) return;
        _currentSnippet = item;
        NameBox.Text = item.Name;
        TriggerBox.Text = item.Trigger;
        ContentBox.Text = item.Content;
        IsEnabledCheck.IsChecked = item.IsEnabled;
        TriggerModeBox.SelectedIndex = item.TriggerMode == TriggerMode.Word ? 1 : 0;
        UpdatePreview();
    }

    private void ContentBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        UpdatePreview();
    }

    private void UpdatePreview()
    {
        string? clip = null;
        try { if (WpfClipboard.ContainsText()) clip = WpfClipboard.GetText(); } catch { }
        var evaluated = VariableEvaluator.Evaluate(ContentBox.Text, DateTime.Now, clip);
        PreviewText.Text = evaluated.Text;
    }

    private void AddSnippet_Click(object sender, RoutedEventArgs e)
    {
        var newItem = new SnippetItem
        {
            Name = "新しいスニペット",
            Trigger = ":new",
            TriggerMode = TriggerMode.Immediate,
            Content = string.Empty,
            IsEnabled = true
        };
        _settings.Snippets.Add(newItem);
        _settings.SaveSnippets();
        LoadSnippetList();
        SnippetListBox.SelectedItem = newItem;
    }

    private void DeleteSnippet_Click(object sender, RoutedEventArgs e)
    {
        if (_currentSnippet == null) return;
        _settings.Snippets.Remove(_currentSnippet);
        _settings.SaveSnippets();
        _currentSnippet = null;
        LoadSnippetList();
        _banner.Show("ClipMind2", "スニペットを削除しました。");
    }

    private void SaveSnippet_Click(object sender, RoutedEventArgs e)
    {
        if (_currentSnippet == null) return;
        _currentSnippet.Name = NameBox.Text.Trim();
        _currentSnippet.Trigger = TriggerBox.Text.Trim();
        _currentSnippet.Content = ContentBox.Text;
        _currentSnippet.IsEnabled = IsEnabledCheck.IsChecked == true;
        _currentSnippet.TriggerMode = TriggerModeBox.SelectedIndex == 1 ? TriggerMode.Word : TriggerMode.Immediate;

        _settings.SaveSnippets();
        LoadSnippetList();
        _banner.Show("ClipMind2", "スニペットを保存しました。");
    }

    private void ExportSnippets_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new SaveFileDialog { Filter = "JSON ファイル (*.json)|*.json", FileName = "clipmind2_snippets.json" };
        if (dlg.ShowDialog() == true)
        {
            _settings.ExportSnippets(dlg.FileName);
            _banner.Show("ClipMind2", "スニペットをエクスポートしました。");
        }
    }

    private void ImportSnippets_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog { Filter = "JSON ファイル (*.json)|*.json" };
        if (dlg.ShowDialog() == true)
        {
            int count = _settings.ImportSnippets(dlg.FileName);
            LoadSnippetList();
            _banner.Show("ClipMind2", $"{count} 件のスニペットをインポートしました。");
        }
    }

    private void SaveGeneralSettings_Click(object sender, RoutedEventArgs e)
    {
        if (int.TryParse(MaxHistoryBox.Text, out int maxCount) && maxCount > 0)
        {
            _settings.Settings.MaxHistoryCount = maxCount;
        }

        _settings.Settings.ClipboardExcludedProcesses = ClipboardExcludedBox.Text
            .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToList();

        _settings.Settings.ExpansionExcludedProcesses = ExpansionExcludedBox.Text
            .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToList();

        _settings.SaveSettings();
        _banner.Show("ClipMind2", "設定を保存しました。");
    }

    private void OpenStartupFolder_Click(object sender, RoutedEventArgs e)
    {
        var startupPath = Environment.GetFolderPath(Environment.SpecialFolder.Startup);
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
        {
            FileName = startupPath,
            UseShellExecute = true
        });
    }

    private void ClearUnpinned_Click(object sender, RoutedEventArgs e)
    {
        _db.ClearUnpinned();
        _banner.Show("ClipMind2", "ピン留め以外のクリップボード履歴を削除しました。", isWarning: true);
    }
}
