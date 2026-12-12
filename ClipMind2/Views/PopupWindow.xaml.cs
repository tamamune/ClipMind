using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using ClipMind2.Models;
using ClipMind2.Native;
using ClipMind2.Services;
using WpfClipboard = System.Windows.Clipboard;
using WpfKeyEventArgs = System.Windows.Input.KeyEventArgs;

namespace ClipMind2.Views;

/// <summary>
/// クリップボード履歴およびスニペットを素早く検索・貼り付けするためのクイックポップアップウィンドウ。
/// </summary>
public partial class PopupWindow : Window
{
    private readonly DatabaseService _db;
    private readonly SettingsService _settings;
    private readonly TextExpansionService _expansion;
    private IntPtr _targetHwnd;
    private bool _isClosing;

    public PopupWindow(DatabaseService db, SettingsService settings, TextExpansionService expansion)
    {
        InitializeComponent();
        _db = db;
        _settings = settings;
        _expansion = expansion;
    }

    /// <summary>
    /// 呼び出し直前のアクティブウィンドウを記録し、画面中央に表示します。
    /// </summary>
    public void ShowAtCenter(IntPtr targetHwnd)
    {
        _targetHwnd = targetHwnd;
        _isClosing = false;

        var workArea = SystemParameters.WorkArea;
        Left = workArea.Left + (workArea.Width - Width) / 2;
        Top = workArea.Top + (workArea.Height - Height) / 3;

        SearchBox.Text = string.Empty;
        RefreshLists();
        Show();
        Activate();
        SearchBox.Focus();
    }

    private void RefreshLists()
    {
        string query = SearchBox.Text;
        SearchPlaceholder.Visibility = string.IsNullOrEmpty(query) ? Visibility.Visible : Visibility.Collapsed;

        if (HistoryTab.IsChecked == true)
        {
            var items = _db.Search(query, 150);
            HistoryList.ItemsSource = items;
            if (items.Count > 0) HistoryList.SelectedIndex = 0;
            else FullPreviewText.Text = string.Empty;
        }
        else
        {
            var snippets = _settings.Snippets
                .Where(s => s.IsEnabled &&
                    (string.IsNullOrWhiteSpace(query) ||
                     s.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                     s.Trigger.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                     s.Content.Contains(query, StringComparison.OrdinalIgnoreCase)))
                .ToList();
            SnippetList.ItemsSource = snippets;
            if (snippets.Count > 0) SnippetList.SelectedIndex = 0;
            else FullPreviewText.Text = string.Empty;
        }
    }

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        RefreshLists();
    }

    private void Tab_Changed(object sender, RoutedEventArgs e)
    {
        if (HistoryList == null || SnippetList == null) return;

        bool isHistory = HistoryTab.IsChecked == true;
        HistoryList.Visibility = isHistory ? Visibility.Visible : Visibility.Collapsed;
        SnippetList.Visibility = isHistory ? Visibility.Collapsed : Visibility.Visible;
        RefreshLists();
        SearchBox.Focus();
    }

    private void HistoryList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (HistoryList.SelectedItem is ClipboardItem item)
        {
            FullPreviewText.Text = item.Content;
        }
    }

    private void SnippetList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (SnippetList.SelectedItem is SnippetItem snippet)
        {
            string? clip = WpfClipboard.ContainsText() ? WpfClipboard.GetText() : string.Empty;
            var evaluated = VariableEvaluator.Evaluate(snippet.Content, DateTime.Now, clip);
            FullPreviewText.Text = evaluated.Text;
        }
    }

    private void Window_PreviewKeyDown(object sender, WpfKeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            SafeClose();
            return;
        }

        if (e.Key == Key.Tab)
        {
            e.Handled = true;
            if (HistoryTab.IsChecked == true) SnippetTab.IsChecked = true;
            else HistoryTab.IsChecked = true;
            return;
        }

        var activeList = HistoryTab.IsChecked == true ? HistoryList : SnippetList;

        if (e.Key == Key.Down)
        {
            e.Handled = true;
            if (activeList.Items.Count > 0 && activeList.SelectedIndex < activeList.Items.Count - 1)
            {
                activeList.SelectedIndex++;
                activeList.ScrollIntoView(activeList.SelectedItem);
            }
            return;
        }

        if (e.Key == Key.Up)
        {
            e.Handled = true;
            if (activeList.SelectedIndex > 0)
            {
                activeList.SelectedIndex--;
                activeList.ScrollIntoView(activeList.SelectedItem);
            }
            return;
        }

        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            _ = PasteSelectedAsync();
            return;
        }

        if (e.Key == Key.P && (Keyboard.Modifiers & ModifierKeys.Control) != 0 && HistoryTab.IsChecked == true)
        {
            e.Handled = true;
            if (HistoryList.SelectedItem is ClipboardItem item)
            {
                _db.TogglePin(item.Id);
                RefreshLists();
            }
            return;
        }

        if (e.Key == Key.Delete && HistoryTab.IsChecked == true && !SearchBox.IsFocused)
        {
            e.Handled = true;
            if (HistoryList.SelectedItem is ClipboardItem item)
            {
                _db.Delete(item.Id);
                RefreshLists();
            }
        }
    }

    private void List_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        _ = PasteSelectedAsync();
    }

    private async Task PasteSelectedAsync()
    {
        string? textToPaste = null;

        if (HistoryTab.IsChecked == true && HistoryList.SelectedItem is ClipboardItem item)
        {
            textToPaste = item.Content;
        }
        else if (SnippetTab.IsChecked == true && SnippetList.SelectedItem is SnippetItem snippet)
        {
            string? clip = WpfClipboard.ContainsText() ? WpfClipboard.GetText() : string.Empty;
            textToPaste = VariableEvaluator.Evaluate(snippet.Content, DateTime.Now, clip).Text;
        }

        SafeClose();

        if (!string.IsNullOrEmpty(textToPaste))
        {
            await _expansion.PasteTextToWindowAsync(_targetHwnd, textToPaste);
        }
    }

    private void Window_Deactivated(object sender, EventArgs e)
    {
        SafeClose();
    }

    private void SafeClose()
    {
        if (_isClosing) return;
        _isClosing = true;
        Hide();
    }
}
