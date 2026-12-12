namespace ClipMind2.Models;

/// <summary>
/// スニペットの展開トリガー発動方式。
/// </summary>
public enum TriggerMode
{
    /// <summary>
    /// トリガー文字列の最後の1文字を入力した瞬間に即時展開する。
    /// </summary>
    Immediate,

    /// <summary>
    /// トリガー文字列の後に区切り文字（Space / Enter / Tab）を入力した瞬間に展開する。
    /// </summary>
    Word
}

/// <summary>
/// 短縮入力スニペットの1件を表すデータモデル。
/// </summary>
public class SnippetItem
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string Name { get; set; } = string.Empty;
    public string Trigger { get; set; } = string.Empty;
    public TriggerMode TriggerMode { get; set; } = TriggerMode.Immediate;
    public string Content { get; set; } = string.Empty;
    public string Category { get; set; } = "一般";
    public bool IsEnabled { get; set; } = true;
}
