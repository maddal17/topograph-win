using System.Diagnostics;
using System.IO;
using System.Text;
using Topograph.Core;
using Xunit;

namespace Topograph.Core.Tests;

public class Phase1SearchMarkdownAndLifecycleTests
{
    [Fact]
    public void WorkspaceSearchEngine_PlainCaseWholeWordRegexInvalidBinaryAndUnsavedBuffer()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"TopographSearchTest-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        try
        {
            var pumlPath = Path.Combine(dir, "auth.puml");
            var sqlPath = Path.Combine(dir, "schema.sql");
            var mdPath = Path.Combine(dir, "notes.md");
            var binPath = Path.Combine(dir, "binary.puml");

            File.WriteAllText(pumlPath, "@startuml\nClient -> AuthService : Login\nAuthService -> TokenStore : Save token\n@enduml\n", Encoding.UTF8);
            File.WriteAllText(sqlPath, "CREATE TABLE auth_sessions (id uuid PRIMARY KEY, token text);\n", Encoding.UTF8);
            File.WriteAllText(mdPath, "# Notes\nReview auth flow with token rotation.\n", Encoding.UTF8);
            File.WriteAllBytes(binPath, [0x41, 0x75, 0x74, 0x68, 0x00, 0x01, 0x02]);

            var scan = WorkspaceScanner.Scan(dir);

            var res1 = WorkspaceSearchEngine.Search(scan.RootNode, new WorkspaceSearchOptions("auth"));
            Assert.Equal(3, res1.Files.Count);
            Assert.Null(res1.RegexError);

            var res2 = WorkspaceSearchEngine.Search(scan.RootNode, new WorkspaceSearchOptions("AuthService", IsCaseSensitive: true));
            Assert.Single(res2.Files);
            Assert.Equal(2, res2.TotalMatchCount);

            var res3 = WorkspaceSearchEngine.Search(scan.RootNode, new WorkspaceSearchOptions("auth", IsWholeWord: true));
            Assert.Single(res3.Files);
            Assert.Equal("notes.md", res3.Files[0].Node.Name);

            var res4 = WorkspaceSearchEngine.Search(
                scan.RootNode,
                new WorkspaceSearchOptions(@"token\s+\w+", IsRegex: true, FileTypeFilter: WorkspaceFileTypeFilter.SqlDdl));
            Assert.Single(res4.Files);
            Assert.Equal("schema.sql", res4.Files[0].Node.Name);

            var res5 = WorkspaceSearchEngine.Search(scan.RootNode, new WorkspaceSearchOptions("[unclosed(", IsRegex: true));
            Assert.NotNull(res5.RegexError);
            Assert.Equal(0, res5.TotalMatchCount);

            var pumlCanon = WorkspaceScanner.CanonicalPath(pumlPath);
            var unsaved = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                [pumlCanon] = "@startuml\nAlice -> Bob : UnsavedNeedle\n@enduml\n"
            };
            var res6 = WorkspaceSearchEngine.Search(scan.RootNode, new WorkspaceSearchOptions("UnsavedNeedle"), unsaved);
            Assert.Single(res6.Files);
            Assert.Equal(2, res6.Files[0].Matches[0].LineNumber);
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void MarkdownPlantUmlSupport_ExtractsBacktickAndTildeBlocksAndNormalizes()
    {
        const string md = """
            # ADR-001

            Some prose.

            ```plantuml
            Alice -> Bob : Hello
            ```

            ```sql
            SELECT 1;
            ```

            ~~~puml
            @startuml
            Bob -> Carol : Done
            @enduml
            ~~~

            ```json
            {"ok": true}
            ```
            """;
        var normalized = md.Replace("\r\n", "\n", StringComparison.Ordinal);
        var blocks = MarkdownPlantUmlSupport.ExtractBlocks(normalized);

        Assert.Equal(2, blocks.Count);
        Assert.Equal(0, blocks[0].Index);
        Assert.Equal(6, blocks[0].StartLine);
        Assert.StartsWith("@startuml", blocks[0].NormalizedSource);
        Assert.EndsWith("@enduml", blocks[0].NormalizedSource);

        Assert.Equal(1, blocks[1].Index);
        Assert.Equal(14, blocks[1].StartLine);
        Assert.DoesNotContain("@startuml\n@startuml", blocks[1].NormalizedSource);

        Assert.Equal(MarkdownPlantUmlSupport.Sha256Hex(blocks[0].NormalizedSource), blocks[0].ContentHash);
    }

    [Fact]
    public async Task PlantUmlRenderService_TerminateSynchronouslyKillsLivePicoWebJvm()
    {
        var diag = PlantUmlRenderService.GetRuntimeDiagnostics();
        if (string.IsNullOrEmpty(diag.JavaPath) || string.IsNullOrEmpty(diag.PlantUmlJarPath))
            return;

        await using var service = new PlantUmlRenderService();
        try
        {
            var result = await service.RenderSvgAsync("@startuml\nA -> B : Ping\n@enduml");
            Assert.Null(result.SyntaxError);
            Assert.NotNull(service.ActiveServerPid);
            int pid = service.ActiveServerPid!.Value;

            using (var alive = Process.GetProcessById(pid))
            {
                Assert.False(alive.HasExited);
            }

            service.TerminateSynchronously();
            Assert.Null(service.ActiveServerPid);

            bool exited = false;
            try
            {
                using var check = Process.GetProcessById(pid);
                exited = check.HasExited || check.WaitForExit(1500);
            }
            catch (ArgumentException)
            {
                exited = true;
            }
            Assert.True(exited, $"PicoWeb JVM PID {pid} should be terminated after TerminateSynchronously()");
        }
        finally
        {
            service.TerminateSynchronously();
        }
    }
}
