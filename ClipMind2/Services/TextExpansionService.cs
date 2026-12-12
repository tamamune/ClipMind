using ClipMind2.Models;
using ClipMind2.Native;
using WpfApplication = System.Windows.Application;
using WpfClipboard = System.Windows.Clipboard;

namespace ClipMind2.Services;

/// <summary>
/// スニペットの展開実行およびクリップボード履歴からの貼り付けを実行するサービス。
/// </summary>
public class TextExpansionService
{
    private readonly ClipboardMonitorService _clipboardMonitor;

    public TextExpansionService(ClipboardMonitorService clipboardMonitor)
    {
        _clipboardMonitor = clipboardMonitor;
    }

    /// <summary>
    /// スニペットを評価し、トリガー文字を削除して展開後テキストを貼り付けます。
    /// </summary>
    public void ExpandSnippetAsync(SnippetItem snippet, int backspaceCount)
    {
        WpfApplication.Current.Dispatcher.InvokeAsync(async () =>
        {
            _clipboardMonitor.IsInternalClipboardOperation = true;
            string? backupText = null;
            bool hasBackup = false;

            try
            {
                if (WpfClipboard.ContainsText())
                {
                    backupText = WpfClipboard.GetText();
                    hasBackup = true;
                }

                var evaluated = VariableEvaluator.Evaluate(snippet.Content, DateTime.Now, backupText);
                if (string.IsNullOrEmpty(evaluated.Text)) return;

                WpfClipboard.SetText(evaluated.Text);

                // トリガー文字列を削除して Ctrl+V で貼り付け
                Win32Api.SendBackspaces(backspaceCount);
                await Task.Delay(25);
                Win32Api.SendCtrlV();

                // {{cursor}} が指定されていた場合は左矢印キーでカーソルを戻す
                if (evaluated.CursorOffsetFromEnd > 0)
                {
                    await Task.Delay(35);
                    Win32Api.SendLeftArrows(evaluated.CursorOffsetFromEnd);
                }

                // 貼り付け先アプリがクリップボードを読み取る時間を確保してから元に戻す
                await Task.Delay(150);
                if (hasBackup && backupText != null)
                {
                    WpfClipboard.SetText(backupText);
                }
            }
            catch
            {
                // クリップボード競合時は無視
            }
            finally
            {
                _clipboardMonitor.IsInternalClipboardOperation = false;
            }
        });
    }

    /// <summary>
    /// ポップアップで選択されたテキストを、直前にアクティブだったウィンドウへ貼り付けます。
    /// </summary>
    public async Task PasteTextToWindowAsync(IntPtr targetHwnd, string text)
    {
        _clipboardMonitor.IsInternalClipboardOperation = true;
        try
        {
            WpfClipboard.SetText(text);
            if (targetHwnd != IntPtr.Zero)
            {
                Win32Api.SetForegroundWindow(targetHwnd);
            }
            await Task.Delay(60);
            Win32Api.SendCtrlV();
            await Task.Delay(120);
        }
        catch
        {
            // 無視
        }
        finally
        {
            _clipboardMonitor.IsInternalClipboardOperation = false;
        }
    }
}
