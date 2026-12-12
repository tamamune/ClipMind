using System.Globalization;
using System.Text.RegularExpressions;

namespace ClipMind2.Services;

/// <summary>
/// 動的変数の評価結果。展開後テキストと、末尾からのカーソル移動文字数を保持する。
/// </summary>
public record EvaluationResult(string Text, int CursorOffsetFromEnd);

/// <summary>
/// {{date:...}} / {{time:...}} / {{weekday}} / {{clipboard}} / {{cursor}} などの動的変数を評価するクラス。
/// </summary>
public static partial class VariableEvaluator
{
    private static readonly CultureInfo JaCulture = new("ja-JP");
    private const string CursorMarker = "{{cursor}}";

    [GeneratedRegex(@"\{\{date(?:([+-]\d+)([dmy]))?(?::([^}]+))?\}\}", RegexOptions.IgnoreCase)]
    private static partial Regex DateRegex();

    [GeneratedRegex(@"\{\{time(?::([^}]+))?\}\}", RegexOptions.IgnoreCase)]
    private static partial Regex TimeRegex();

    [GeneratedRegex(@"\{\{weekday(?::([^}]+))?\}\}", RegexOptions.IgnoreCase)]
    private static partial Regex WeekdayRegex();

    /// <summary>
    /// テンプレート文字列内の動的変数を評価し、展開後テキストとカーソル位置を返します。
    /// </summary>
    public static EvaluationResult Evaluate(string template, DateTime now, string? clipboardText)
    {
        if (string.IsNullOrEmpty(template))
            return new EvaluationResult(string.Empty, 0);

        string result = template;

        // {{date}} / {{date+1d:yyyy年MM月dd日}}
        result = DateRegex().Replace(result, match =>
        {
            var targetDate = now;
            if (match.Groups[1].Success && match.Groups[2].Success)
            {
                int offset = int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
                string unit = match.Groups[2].Value.ToLowerInvariant();
                targetDate = unit switch
                {
                    "d" => targetDate.AddDays(offset),
                    "m" => targetDate.AddMonths(offset),
                    "y" => targetDate.AddYears(offset),
                    _ => targetDate
                };
            }

            string format = match.Groups[3].Success ? match.Groups[3].Value : "yyyy-MM-dd";
            try
            {
                return targetDate.ToString(format, JaCulture);
            }
            catch
            {
                return targetDate.ToString("yyyy-MM-dd", JaCulture);
            }
        });

        // {{time:HH:mm}}
        result = TimeRegex().Replace(result, match =>
        {
            string format = match.Groups[1].Success ? match.Groups[1].Value : "HH:mm";
            try
            {
                return now.ToString(format, JaCulture);
            }
            catch
            {
                return now.ToString("HH:mm", JaCulture);
            }
        });

        // {{weekday}} / {{weekday:dddd}}
        result = WeekdayRegex().Replace(result, match =>
        {
            string format = match.Groups[1].Success ? match.Groups[1].Value : "ddd";
            try
            {
                return now.ToString(format, JaCulture);
            }
            catch
            {
                return now.ToString("ddd", JaCulture);
            }
        });

        // {{clipboard}}
        result = result.Replace("{{clipboard}}", clipboardText ?? string.Empty, StringComparison.OrdinalIgnoreCase);

        // {{cursor}} の位置計算（最初の1つのみ有効）
        int cursorOffset = 0;
        int cursorIdx = result.IndexOf(CursorMarker, StringComparison.OrdinalIgnoreCase);
        if (cursorIdx >= 0)
        {
            string afterCursor = result[(cursorIdx + CursorMarker.Length)..];
            // \r\n は1回の Left キー移動としてカウントするため正規化する
            cursorOffset = afterCursor.Replace("\r\n", "\n").Length;
            result = result.Remove(cursorIdx, CursorMarker.Length);
        }

        return new EvaluationResult(result, cursorOffset);
    }
}
