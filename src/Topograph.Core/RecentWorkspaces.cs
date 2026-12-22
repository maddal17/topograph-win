namespace Topograph.Core;

public sealed record RecentWorkspaceEntry(
    string Path,
    string Name,
    DateTimeOffset LastOpenedAt);

public static class RecentWorkspacesHelper
{
    public const int MaxEntries = 10;

    public static List<RecentWorkspaceEntry> Normalize(IEnumerable<RecentWorkspaceEntry>? entries, bool pruneMissing = true)
    {
        if (entries is null) return [];
        var seen = new HashSet<string>(OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);
        var result = new List<RecentWorkspaceEntry>();

        foreach (var entry in entries.OrderByDescending(e => e.LastOpenedAt))
        {
            if (string.IsNullOrWhiteSpace(entry.Path)) continue;
            string full;
            try { full = System.IO.Path.GetFullPath(entry.Path); }
            catch { continue; }
            if (pruneMissing && !Directory.Exists(full)) continue;
            if (!seen.Add(full)) continue;

            var name = string.IsNullOrWhiteSpace(entry.Name)
                ? (System.IO.Path.GetFileName(full.TrimEnd(System.IO.Path.DirectorySeparatorChar, System.IO.Path.AltDirectorySeparatorChar)) is { Length: > 0 } n ? n : full)
                : entry.Name;
            result.Add(new RecentWorkspaceEntry(full, name, entry.LastOpenedAt));
            if (result.Count >= MaxEntries) break;
        }
        return result;
    }

    public static List<RecentWorkspaceEntry> Record(
        IEnumerable<RecentWorkspaceEntry>? existing,
        string folderPath,
        DateTimeOffset? openedAt = null)
    {
        var full = System.IO.Path.GetFullPath(folderPath);
        var name = System.IO.Path.GetFileName(full.TrimEnd(System.IO.Path.DirectorySeparatorChar, System.IO.Path.AltDirectorySeparatorChar));
        if (string.IsNullOrWhiteSpace(name)) name = full;

        var list = new List<RecentWorkspaceEntry>
        {
            new(full, name, openedAt ?? DateTimeOffset.UtcNow)
        };
        if (existing is not null) list.AddRange(existing);
        return Normalize(list, pruneMissing: false);
    }

    public static List<RecentWorkspaceEntry> Remove(IEnumerable<RecentWorkspaceEntry>? existing, string folderPath)
    {
        if (existing is null) return [];
        var target = System.IO.Path.GetFullPath(folderPath);
        var comp = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        return existing
            .Where(e =>
            {
                try { return !string.Equals(System.IO.Path.GetFullPath(e.Path), target, comp); }
                catch { return true; }
            })
            .ToList();
    }
}
