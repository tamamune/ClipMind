using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using ClipMind2.Models;

namespace ClipMind2.Services;

/// <summary>
/// アプリ設定（settings.json）およびスニペット（snippets.json）の読み書きを管理するサービス。
/// </summary>
public class SettingsService
{

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly string _settingsPath;
    private readonly string _snippetsPath;

    public AppSettings Settings { get; private set; } = new();
    public List<SnippetItem> Snippets { get; private set; } = [];

    public SettingsService(string? baseDirectory = null)
    {
        var dir = baseDirectory ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "ClipMind2");
        Directory.CreateDirectory(dir);

        _settingsPath = Path.Combine(dir, "settings.json");
        _snippetsPath = Path.Combine(dir, "snippets.json");

        Load();
    }

    public void Load()
    {
        if (File.Exists(_settingsPath))
        {
            try
            {
                var json = File.ReadAllText(_settingsPath);
                Settings = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions) ?? new AppSettings();
            }
            catch
            {
                Settings = new AppSettings();
            }
        }
        else
        {
            Settings = new AppSettings();
            SaveSettings();
        }

        if (File.Exists(_snippetsPath))
        {
            try
            {
                var json = File.ReadAllText(_snippetsPath);
                Snippets = JsonSerializer.Deserialize<List<SnippetItem>>(json, JsonOptions) ?? CreateDefaultSnippets();
            }
            catch
            {
                Snippets = CreateDefaultSnippets();
            }
        }
        else
        {
            Snippets = CreateDefaultSnippets();
            SaveSnippets();
        }
    }

    public void SaveSettings()
    {
        var json = JsonSerializer.Serialize(Settings, JsonOptions);
        File.WriteAllText(_settingsPath, json);
    }

    public void SaveSnippets()
    {
        var json = JsonSerializer.Serialize(Snippets, JsonOptions);
        File.WriteAllText(_snippetsPath, json);
    }

    public void ExportSnippets(string filePath)
    {
        var json = JsonSerializer.Serialize(Snippets, JsonOptions);
        File.WriteAllText(filePath, json);
    }

    public int ImportSnippets(string filePath)
    {
        var json = File.ReadAllText(filePath);
        var imported = JsonSerializer.Deserialize<List<SnippetItem>>(json, JsonOptions);
        if (imported == null) return 0;

        int addedCount = 0;
        foreach (var item in imported)
        {
            if (string.IsNullOrWhiteSpace(item.Trigger)) continue;
            if (Snippets.All(s => s.Trigger != item.Trigger))
            {
                item.Id = Guid.NewGuid().ToString();
                Snippets.Add(item);
                addedCount++;
            }
        }
        SaveSnippets();
        return addedCount;
    }

    /// <summary>
    /// 初回起動時に登録されるデフォルトスニペットを生成します。
    /// </summary>
    private static List<SnippetItem> CreateDefaultSnippets() =>
    [
        new SnippetItem
        {
            Name = "今日の日付（和文）",
            Trigger = ":data",
            TriggerMode = TriggerMode.Immediate,
            Content = "{{date:yyyy年MM月dd日}}",
            Category = "日付",
            IsEnabled = true
        },
        new SnippetItem
        {
            Name = "今日の日付（ISO）",
            Trigger = ":date",
            TriggerMode = TriggerMode.Immediate,
            Content = "{{date:yyyy-MM-dd}}",
            Category = "日付",
            IsEnabled = true
        },
        new SnippetItem
        {
            Name = "現在時刻",
            Trigger = ":time",
            TriggerMode = TriggerMode.Immediate,
            Content = "{{time:HH:mm}}",
            Category = "日付",
            IsEnabled = true
        },
        new SnippetItem
        {
            Name = "現在日時",
            Trigger = ":now",
            TriggerMode = TriggerMode.Immediate,
            Content = "{{date:yyyy/MM/dd}} {{time:HH:mm}}",
            Category = "日付",
            IsEnabled = true
        },
        new SnippetItem
        {
            Name = "明日の日付（和文）",
            Trigger = ":tomorrow",
            TriggerMode = TriggerMode.Immediate,
            Content = "{{date+1d:yyyy年MM月dd日}}",
            Category = "日付",
            IsEnabled = true
        },
        new SnippetItem
        {
            Name = "カギカッコ（カーソル中央）",
            Trigger = ":quote",
            TriggerMode = TriggerMode.Immediate,
            Content = "「{{cursor}}」",
            Category = "記号",
            IsEnabled = true
        }
    ];
}
