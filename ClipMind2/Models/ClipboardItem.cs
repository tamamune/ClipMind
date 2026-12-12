namespace ClipMind2.Models;

/// <summary>
/// クリップボード履歴の1件を表すデータモデル。
/// </summary>
public class ClipboardItem
{
    public long Id { get; set; }
    public string Content { get; set; } = string.Empty;
    public string ContentHash { get; set; } = string.Empty;
    public string SourceApp { get; set; } = string.Empty;
    public bool IsPinned { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    /// <summary>
    /// 一覧表示用の1行プレビュー文字列を取得します。
    /// </summary>
    public string PreviewText
    {
        get
        {
            if (string.IsNullOrEmpty(Content)) return string.Empty;
            var singleLine = Content.Replace("\r\n", " ↵ ").Replace("\n", " ↵ ").Replace("\t", " ");
            return singleLine.Length > 120 ? singleLine[..120] + "…" : singleLine;
        }
    }

    /// <summary>
    /// 一覧のメタ情報表示用テキスト（アプリ名・更新時刻）。
    /// </summary>
    public string MetaText =>
        string.IsNullOrEmpty(SourceApp)
            ? UpdatedAt.ToString("MM/dd HH:mm")
            : $"{SourceApp} · {UpdatedAt:MM/dd HH:mm}";
}
