using System.IO;
using Topograph.Core;
using Xunit;

namespace Topograph.Core.Tests;

public class Phase2ManualAndRecentsTests
{
    [Fact]
    public void ManualCatalogBundle_AllChaptersPresentValidAndSearchable()
    {
        var manualDir = ManualCatalog.ResolveManualDirectory();
        Assert.NotNull(manualDir);

        var chapters = ManualCatalog.LoadChapters(manualDir);
        Assert.True(chapters.Count >= 8, $"Expected >=8 manual chapters, got {chapters.Count}");

        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var ch in chapters)
        {
            Assert.True(ids.Add(ch.Id), $"Duplicate manual chapter id: {ch.Id}");
            var text = ManualCatalog.LoadChapterContent(ch, manualDir);
            Assert.True(text.Trim().Length > 100, $"Manual chapter {ch.File} looks empty");
        }

        var pumlChapter = chapters.First(c => c.File == "02-plantuml.md");
        var pumlText = ManualCatalog.LoadChapterContent(pumlChapter, manualDir);
        var blocks = MarkdownPlantUmlSupport.ExtractBlocks(pumlText);
        Assert.NotEmpty(blocks);

        var pumlHits = ManualCatalog.SearchChapters(chapters, "PlantUML", manualDir);
        Assert.NotEmpty(pumlHits);
        var pgHits = ManualCatalog.SearchChapters(chapters, "PostgreSQL", manualDir);
        Assert.NotEmpty(pgHits);
    }

    [Fact]
    public void RecentWorkspacesHelper_DeduplicatesCapsAndPrunesMissing()
    {
        var root = Path.Combine(Path.GetTempPath(), $"TopographRecents-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        try
        {
            var dirs = new List<string>();
            for (int i = 0; i < 12; i++)
            {
                var d = Path.Combine(root, $"ws-{i:D2}");
                Directory.CreateDirectory(d);
                dirs.Add(d);
            }

            List<RecentWorkspaceEntry> list = [];
            var t0 = DateTimeOffset.UtcNow.AddMinutes(-20);
            for (int i = 0; i < dirs.Count; i++)
            {
                list = RecentWorkspacesHelper.Record(list, dirs[i], t0.AddMinutes(i));
            }
            Assert.Equal(RecentWorkspacesHelper.MaxEntries, list.Count);
            Assert.Equal(dirs[^1], list[0].Path);

            // Re-record an older entry -> moves to top without duplicating
            list = RecentWorkspacesHelper.Record(list, dirs[5], t0.AddMinutes(30));
            Assert.Equal(RecentWorkspacesHelper.MaxEntries, list.Count);
            Assert.Equal(dirs[5], list[0].Path);
            Assert.Single(list, e => string.Equals(e.Path, dirs[5], StringComparison.OrdinalIgnoreCase));

            // Remove missing directory and prune
            Directory.Delete(dirs[5]);
            var pruned = RecentWorkspacesHelper.Normalize(list, pruneMissing: true);
            Assert.DoesNotContain(pruned, e => string.Equals(e.Path, dirs[5], StringComparison.OrdinalIgnoreCase));

            // Explicit remove
            var afterRemove = RecentWorkspacesHelper.Remove(pruned, dirs[^1]);
            Assert.DoesNotContain(afterRemove, e => string.Equals(e.Path, dirs[^1], StringComparison.OrdinalIgnoreCase));
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
        }
    }
}
