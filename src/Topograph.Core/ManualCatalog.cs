using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Topograph.Core;

public sealed record ManualChapterEntry(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("title")] string Title,
    [property: JsonPropertyName("icon")] string Icon,
    [property: JsonPropertyName("file")] string File,
    [property: JsonPropertyName("summary")] string Summary);

public static class ManualCatalog
{
    public static string? ResolveManualDirectory()
    {
        var startDirs = new[]
        {
            AppContext.BaseDirectory,
            Environment.CurrentDirectory
        };

        foreach (var start in startDirs)
        {
            var dir = start;
            for (int depth = 0; depth < 8 && !string.IsNullOrEmpty(dir); depth++)
            {
                string[] candidates =
                [
                    Path.Combine(dir, "Resources", "manual"),
                    Path.Combine(dir, "resources", "manual"),
                    Path.Combine(dir, "shared", "manual")
                ];
                foreach (var c in candidates)
                {
                    if (File.Exists(Path.Combine(c, "manifest.json")))
                        return c;
                }
                var parent = Directory.GetParent(dir)?.FullName;
                if (string.Equals(parent, dir, StringComparison.OrdinalIgnoreCase)) break;
                dir = parent;
            }
        }
        return null;
    }

    public static List<ManualChapterEntry> LoadChapters(string? manualDirectory = null)
    {
        var dir = manualDirectory ?? ResolveManualDirectory();
        if (string.IsNullOrEmpty(dir)) return [];
        var manifestPath = Path.Combine(dir, "manifest.json");
        if (!File.Exists(manifestPath)) return [];
        try
        {
            var json = File.ReadAllText(manifestPath, Encoding.UTF8);
            return JsonSerializer.Deserialize<List<ManualChapterEntry>>(json) ?? [];
        }
        catch
        {
            return [];
        }
    }

    public static string LoadChapterContent(ManualChapterEntry chapter, string? manualDirectory = null)
    {
        var dir = manualDirectory ?? ResolveManualDirectory();
        if (string.IsNullOrEmpty(dir)) return string.Empty;
        var path = Path.Combine(dir, chapter.File);
        if (!File.Exists(path)) return $"# {chapter.Title}\n\nChapter file `{chapter.File}` was not found.";
        try
        {
            return File.ReadAllText(path, Encoding.UTF8);
        }
        catch (Exception ex)
        {
            return $"# {chapter.Title}\n\nFailed to read chapter: {ex.Message}";
        }
    }

    public static List<ManualChapterEntry> SearchChapters(
        IReadOnlyList<ManualChapterEntry> chapters,
        string? query,
        string? manualDirectory = null)
    {
        var q = (query ?? string.Empty).Trim();
        if (q.Length == 0) return [.. chapters];

        var dir = manualDirectory ?? ResolveManualDirectory();
        var matches = new List<ManualChapterEntry>();
        foreach (var ch in chapters)
        {
            if (ch.Title.Contains(q, StringComparison.OrdinalIgnoreCase)
                || ch.Summary.Contains(q, StringComparison.OrdinalIgnoreCase))
            {
                matches.Add(ch);
                continue;
            }
            if (!string.IsNullOrEmpty(dir))
            {
                var body = LoadChapterContent(ch, dir);
                if (body.Contains(q, StringComparison.OrdinalIgnoreCase))
                    matches.Add(ch);
            }
        }
        return matches;
    }
}
