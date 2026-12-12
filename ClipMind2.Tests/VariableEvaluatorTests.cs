using ClipMind2.Services;

namespace ClipMind2.Tests;

public class VariableEvaluatorTests
{
    private static readonly DateTime FixedNow = new(2026, 12, 12, 15, 40, 0);

    [Fact]
    public void Evaluate_DateJapaneseFormat_Returns2026Nen12Gatsu12Nichi()
    {
        var result = VariableEvaluator.Evaluate("{{date:yyyy年MM月dd日}}", FixedNow, null);
        Assert.Equal("2026年12月12日", result.Text);
        Assert.Equal(0, result.CursorOffsetFromEnd);
    }

    [Fact]
    public void Evaluate_DateOffsets_WorkCorrectly()
    {
        Assert.Equal("2026年12月13日", VariableEvaluator.Evaluate("{{date+1d:yyyy年MM月dd日}}", FixedNow, null).Text);
        Assert.Equal("2026-12-05", VariableEvaluator.Evaluate("{{date-7d:yyyy-MM-dd}}", FixedNow, null).Text);
        Assert.Equal("2027-01-12", VariableEvaluator.Evaluate("{{date+1m:yyyy-MM-dd}}", FixedNow, null).Text);
    }

    [Fact]
    public void Evaluate_TimeAndWeekday_WorkCorrectly()
    {
        Assert.Equal("15:40", VariableEvaluator.Evaluate("{{time:HH:mm}}", FixedNow, null).Text);
        Assert.Equal("土", VariableEvaluator.Evaluate("{{weekday}}", FixedNow, null).Text);
    }

    [Fact]
    public void Evaluate_ClipboardAndCursor_WorkCorrectly()
    {
        var result = VariableEvaluator.Evaluate("[{{clipboard}}]({{cursor}})", FixedNow, "リンク");
        Assert.Equal("[リンク]()", result.Text);
        Assert.Equal(1, result.CursorOffsetFromEnd);
    }
}
