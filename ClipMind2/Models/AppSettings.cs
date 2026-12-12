using ClipMind2.Native;

namespace ClipMind2.Models;

/// <summary>
/// アプリケーション全体の設定を保持するモデル。
/// </summary>
public class AppSettings
{
    /// <summary>
    /// クリップボード履歴の最大保存件数（ピン留め項目は除外対象外）。
    /// </summary>
    public int MaxHistoryCount { get; set; } = 500;

    /// <summary>
    /// クリップボード履歴の記録を除外するプロセス名（拡張子なし・大文字小文字区別なし）。
    /// </summary>
    public List<string> ClipboardExcludedProcesses { get; set; } =
    [
        "KeePass",
        "KeePassXC",
        "1Password",
        "Bitwarden",
        "LastPass"
    ];

    /// <summary>
    /// テキスト展開を無効化するプロセス名（拡張子なし・大文字小文字区別なし）。
    /// </summary>
    public List<string> ExpansionExcludedProcesses { get; set; } = [];

    /// <summary>
    /// クイックポップアップ呼び出しの修飾キー（デフォルト: Alt）。
    /// </summary>
    public uint HotkeyModifiers { get; set; } = Win32Api.MOD_ALT;

    /// <summary>
    /// クイックポップアップ呼び出しの仮想キー（デフォルト: V）。
    /// </summary>
    public uint HotkeyKey { get; set; } = Win32Api.VK_V;

    /// <summary>
    /// Windows 起動時に自動起動するかどうか。
    /// </summary>
    public bool RunAtStartup { get; set; } = false;
}
