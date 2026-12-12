using ClipMind2.Services;

namespace ClipMind2.Tests;

public class DatabaseServiceTests
{
    [Fact]
    public void AddOrUpdate_DeduplicatesAndMovesToTop()
    {
        using var db = new DatabaseService(":memory:");
        db.AddOrUpdate("first", "notepad");
        Thread.Sleep(10);
        db.AddOrUpdate("second", "notepad");
        Thread.Sleep(10);
        db.AddOrUpdate("first", "code"); // 重複

        var results = db.Search();
        Assert.Equal(2, results.Count);
        Assert.Equal("first", results[0].Content);
        Assert.Equal("code", results[0].SourceApp);
    }

    [Fact]
    public void AddOrUpdate_RespectsMaxLimit_ExceptPinned()
    {
        using var db = new DatabaseService(":memory:");
        db.AddOrUpdate("pinned-item", "app", maxHistoryCount: 2);
        var pinned = db.Search().First();
        db.TogglePin(pinned.Id);

        db.AddOrUpdate("item-1", "app", maxHistoryCount: 2);
        Thread.Sleep(10);
        db.AddOrUpdate("item-2", "app", maxHistoryCount: 2);
        Thread.Sleep(10);
        db.AddOrUpdate("item-3", "app", maxHistoryCount: 2);

        var results = db.Search();
        Assert.Equal(3, results.Count); // ピン留め1件 + 非ピン留め2件
        Assert.Contains(results, r => r.Content == "pinned-item" && r.IsPinned);
        Assert.DoesNotContain(results, r => r.Content == "item-1");
    }

    [Fact]
    public void Search_MultipleKeywordsAndMatch_WorksCorrectly()
    {
        using var db = new DatabaseService(":memory:");
        db.AddOrUpdate("Hello World from ClipMind2", "app");
        db.AddOrUpdate("Hello CSharp", "app");

        var results = db.Search("Hello ClipMind2");
        Assert.Single(results);
        Assert.Equal("Hello World from ClipMind2", results[0].Content);
    }
}
