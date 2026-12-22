using System.Diagnostics;
using System.Text;
using System.Text.Json;
using Topograph.Core;
using Xunit;

namespace Topograph.Core.Tests;

public class TopographCliAndEdgeCaseTests
{
    [Fact]
    public async Task Cli_HelpVersionTemplatesEncodeAndErrorHandling()
    {
        Assert.True(TopographCli.ShouldHandle(["--version"]));
        Assert.True(TopographCli.ShouldHandle(["render", "a.puml"]));
        Assert.False(TopographCli.ShouldHandle(["arch.puml"]));

        Assert.Equal(0, await TopographCli.RunAsync(["--version"]));
        Assert.Equal(0, await TopographCli.RunAsync(["--help"]));
        Assert.Equal(0, await TopographCli.RunAsync(["help"]));
        Assert.Equal(0, await TopographCli.RunAsync(["templates", "--json"]));

        const string sample = "@startuml\nAlice -> Bob : Ping\n@enduml";
        Assert.Equal(0, await TopographCli.RunAsync(["encode", "--code", sample, "--json"]));

        // Invalid / mutually exclusive CLI flags should return non-zero (1)
        Assert.Equal(1, await TopographCli.RunAsync(["bogus-subcommand"]));
        Assert.Equal(1, await TopographCli.RunAsync(["render"]));
        Assert.Equal(1, await TopographCli.RunAsync(["render", "--code", sample, "--scale", "2", "--width", "800", "-o", "out.png"]));
        Assert.Equal(1, await TopographCli.RunAsync(["render", "--code", sample, "-o", "-", "--json"]));
        Assert.Equal(1, await TopographCli.RunAsync(["render", "--code", sample, "--scale", "99", "-o", "out.png"]));
        Assert.Equal(1, await TopographCli.RunAsync(["render", "--code", sample, "--width", "50", "-o", "out.png"]));
        Assert.Equal(1, await TopographCli.RunAsync(["render", "--code", sample, "--quality", "0.1", "-o", "out.jpg"]));
        Assert.Equal(1, await TopographCli.RunAsync(["render", "--code", sample, "--background", "not-a-color", "-o", "out.jpg"]));
        Assert.Equal(1, await TopographCli.RunAsync(["render", "--code", sample, "--direction", "diagonal", "-o", "out.png"]));
        Assert.Equal(1, await TopographCli.RunAsync(["render", "--code", sample, "--linetype", "zigzag", "-o", "out.png"]));
        Assert.Equal(1, await TopographCli.RunAsync(["validate"]));
        Assert.Equal(1, await TopographCli.RunAsync(["encode"]));
        Assert.Equal(1, await TopographCli.RunAsync(["templates", "--bogus"]));
    }

    [Fact]
    public async Task Cli_ValidatesAllSupportedFormats()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"TopographCliVal-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        try
        {
            var goodBpmn = Path.Combine(tempDir, "good.bpmn");
            var badBpmn = Path.Combine(tempDir, "bad.bpmn");
            var goodDrawio = Path.Combine(tempDir, "good.drawio");
            var badDrawio = Path.Combine(tempDir, "bad.drawio");
            var goodSwaggerJson = Path.Combine(tempDir, "swagger.json");
            var badSwaggerJson = Path.Combine(tempDir, "bad-swagger.json");
            var goodSwaggerYaml = Path.Combine(tempDir, "openapi.yaml");
            var badSwaggerYaml = Path.Combine(tempDir, "bad-openapi.yaml");
            var goodMd = Path.Combine(tempDir, "readme.md");

            File.WriteAllText(goodBpmn, TemplateStore.BlankBpmnTemplateCode, Encoding.UTF8);
            File.WriteAllText(badBpmn, "<bpmn:definitions><broken", Encoding.UTF8);
            File.WriteAllText(goodDrawio, WhiteboardSupport.StarterArchitectureXml, Encoding.UTF8);
            File.WriteAllText(badDrawio, "<mxfile><broken", Encoding.UTF8);
            File.WriteAllText(goodSwaggerJson, "{\"openapi\":\"3.0.3\",\"info\":{\"title\":\"T\",\"version\":\"1\"},\"paths\":{}}", Encoding.UTF8);
            File.WriteAllText(badSwaggerJson, "{\"foo\":\"bar\"}", Encoding.UTF8);
            File.WriteAllText(goodSwaggerYaml, "openapi: 3.1.0\ninfo:\n  title: Y\n  version: 1\npaths: {}\n", Encoding.UTF8);
            File.WriteAllText(badSwaggerYaml, "title: not an openapi spec\n", Encoding.UTF8);
            File.WriteAllText(goodMd, "# Hello\n\nSome markdown content.\n", Encoding.UTF8);

            Assert.Equal(0, await TopographCli.RunAsync(["validate", goodBpmn, "--json"]));
            Assert.Equal(2, await TopographCli.RunAsync(["validate", badBpmn, "--json"]));
            Assert.Equal(0, await TopographCli.RunAsync(["validate", goodDrawio, "--json"]));
            Assert.Equal(2, await TopographCli.RunAsync(["validate", badDrawio, "--json"]));
            Assert.Equal(0, await TopographCli.RunAsync(["validate", goodSwaggerJson, "--json"]));
            Assert.Equal(2, await TopographCli.RunAsync(["validate", badSwaggerJson, "--json"]));
            Assert.Equal(0, await TopographCli.RunAsync(["validate", goodSwaggerYaml, "--json"]));
            Assert.Equal(2, await TopographCli.RunAsync(["validate", badSwaggerYaml, "--json"]));
            Assert.Equal(0, await TopographCli.RunAsync(["validate", goodMd, "--json"]));
        }
        finally
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public async Task Cli_And_RenderService_HandleLocalIncludesAndExportsIfRuntimeAvailable()
    {
        var diag = PlantUmlRenderService.GetRuntimeDiagnostics();
        if (string.IsNullOrWhiteSpace(diag.JavaPath) || string.IsNullOrWhiteSpace(diag.PlantUmlJarPath))
        {
            return;
        }

        var tempDir = Path.Combine(Path.GetTempPath(), $"TopographInc-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        try
        {
            var incPath = Path.Combine(tempDir, "defs.iuml");
            var pumlPath = Path.Combine(tempDir, "main.puml");
            var jpgOut = Path.Combine(tempDir, "main.jpg");
            var svgOut = Path.Combine(tempDir, "main.svg");

            File.WriteAllText(incPath, "component \"IncludedSvc\" as Inc\n", Encoding.UTF8);
            File.WriteAllText(pumlPath, "@startuml\n!include defs.iuml\n[Client] --> Inc : Hello\n@enduml\n", Encoding.UTF8);

            await using var svc = new PlantUmlRenderService();
            var svgRes = await svc.RenderSvgAsync(File.ReadAllText(pumlPath), documentPath: pumlPath);
            Assert.Null(svgRes.SyntaxError);
            Assert.Contains("IncludedSvc", svgRes.SvgString, StringComparison.Ordinal);

            Assert.Equal(0, await TopographCli.RunAsync([
                "render", "-i", pumlPath, "-o", jpgOut,
                "--width", "900", "--quality", "0.9", "--background", "#FFFFFF",
                "--theme", "blueprint", "--direction", "lr", "--linetype", "ortho", "--no-shadow", "--json"
            ]));
            Assert.True(File.Exists(jpgOut));
            var jpgBytes = File.ReadAllBytes(jpgOut);
            Assert.True(jpgBytes.Length > 1000 && jpgBytes[0] == 0xFF && jpgBytes[1] == 0xD8);

            Assert.Equal(0, await TopographCli.RunAsync(["render", "-i", pumlPath, "-o", svgOut, "--json"]));
            Assert.Contains("<svg", File.ReadAllText(svgOut, Encoding.UTF8), StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void ParamsSync_AllSectionRoundTripsAndResets()
    {
        var p = new DiagramParameters
        {
            TargetWidth = 1200,
            RankSpacing = 55,
            Padding = 12,
            Monochrome = true,
            ElementBorderColor = "#2563EB",
            FontColor = "#0F172A",
            ArrowColor = "#334155",
            RoundCorner = 8,
            ElementBorderThickness = 2.0,
            ArrowThickness = 1.5,
            ResponseMessageBelowArrow = true,
            LifelineStrategy = SequenceLifelineStrategy.Solid,
            BoxPadding = 10,
            HideCircle = true,
            HideEmptyMembers = true,
            ClassAttributeIconSize = 0,
            ComponentStyle = ComponentVisualStyle.Uml2,
            ActorStyle = ActorVisualStyle.Awesome,
            HideEmptyDescription = true,
            ConditionStyle = ActivityConditionStyle.Diamond,
            WrapWidth = 220
        };

        var applied = DiagramParamsSyncEngine.Apply(p, "@startuml\nA -> B\n@enduml\n");
        var reparsed = DiagramParamsSyncEngine.Parse(applied);

        Assert.Equal(1200, reparsed.TargetWidth);
        Assert.Equal(55, reparsed.RankSpacing);
        Assert.Equal(12, reparsed.Padding);
        Assert.True(reparsed.Monochrome);
        Assert.Equal("#2563EB", reparsed.ElementBorderColor);
        Assert.Equal("#0F172A", reparsed.FontColor);
        Assert.Equal("#334155", reparsed.ArrowColor);
        Assert.Equal(8, reparsed.RoundCorner);
        Assert.Equal(2.0, reparsed.ElementBorderThickness);
        Assert.Equal(1.5, reparsed.ArrowThickness);
        Assert.True(reparsed.ResponseMessageBelowArrow);
        Assert.Equal(SequenceLifelineStrategy.Solid, reparsed.LifelineStrategy);
        Assert.Equal(10, reparsed.BoxPadding);
        Assert.True(reparsed.HideCircle);
        Assert.True(reparsed.HideEmptyMembers);
        Assert.Equal(0, reparsed.ClassAttributeIconSize);
        Assert.Equal(ComponentVisualStyle.Uml2, reparsed.ComponentStyle);
        Assert.Equal(ActorVisualStyle.Awesome, reparsed.ActorStyle);
        Assert.True(reparsed.HideEmptyDescription);
        Assert.Equal(ActivityConditionStyle.Diamond, reparsed.ConditionStyle);
        Assert.Equal(220, reparsed.WrapWidth);

        reparsed.ResetSequence();
        Assert.Equal(0, reparsed.SequenceActiveCount);
        reparsed.ResetErClass();
        Assert.Equal(0, reparsed.ErClassActiveCount);
        reparsed.ResetComponentDeployment();
        Assert.Equal(0, reparsed.ComponentActiveCount);
        reparsed.ResetActivityState();
        Assert.Equal(0, reparsed.ActivityStateActiveCount);
        reparsed.ResetMindmap();
        Assert.Equal(0, reparsed.MindmapActiveCount);
    }

    [Fact]
    public void Validators_And_WorkspaceScanner_HandleAllEdgeCases()
    {
        // Whiteboard XML edge cases
        Assert.NotNull(WhiteboardXmlValidator.Validate(""));
        Assert.NotNull(WhiteboardXmlValidator.Validate("   "));
        Assert.Null(WhiteboardXmlValidator.Validate("<mxGraphModel><root><mxCell id=\"0\"/></root></mxGraphModel>"));
        Assert.True(WhiteboardSupport.IsWhiteboardContent("<mxGraphModel><root/></mxGraphModel>"));
        Assert.False(WhiteboardSupport.IsWhiteboardContent("@startuml\nA->B\n@enduml"));

        // Swagger validator edge cases
        Assert.NotNull(SwaggerValidator.Validate(""));
        Assert.Null(SwaggerValidator.Validate("{\"swagger\":\"2.0\",\"info\":{\"title\":\"Legacy\",\"version\":\"1\"},\"paths\":{}}"));
        Assert.Null(SwaggerValidator.Validate("swagger: \"2.0\"\ninfo:\n  title: Legacy YAML\n  version: \"1\"\npaths: {}\n"));
        Assert.NotNull(SwaggerValidator.Validate("[1,2,3]"));
        Assert.True(SwaggerValidator.IsSwaggerContent("openapi: 3.1.0\ninfo:\n  title: X"));
        Assert.False(SwaggerValidator.IsSwaggerContent("# Just markdown"));

        // WorkspaceScanner filters & ignored directories
        var root = Path.Combine(Path.GetTempPath(), $"TopographEdges-{Guid.NewGuid():N}");
        var nm = Path.Combine(root, "node_modules");
        var bin = Path.Combine(root, "bin");
        Directory.CreateDirectory(nm);
        Directory.CreateDirectory(bin);
        try
        {
            File.WriteAllText(Path.Combine(nm, "ignored.puml"), "@startuml\nA->B\n@enduml");
            File.WriteAllText(Path.Combine(bin, "ignored.bpmn"), TemplateStore.BlankBpmnTemplateCode);
            File.WriteAllText(Path.Combine(root, "seq.puml"), "@startuml\nA->B\n@enduml");
            File.WriteAllText(Path.Combine(root, "flow.bpmn"), TemplateStore.BlankBpmnTemplateCode);
            File.WriteAllText(Path.Combine(root, "board.drawio"), WhiteboardSupport.BlankWhiteboardXml);
            File.WriteAllText(Path.Combine(root, "doc.md"), "# Doc");
            File.WriteAllText(Path.Combine(root, "openapi.yaml"), "openapi: 3.0.0\ninfo:\n  title: A\n  version: 1\npaths: {}\n");

            var scan = WorkspaceScanner.Scan(root);
            var expanded = WorkspaceScanner.AllDirectoryPaths(scan.RootNode);
            var all = WorkspaceScanner.FlattenVisible(scan.RootNode, expanded, "", WorkspaceFileTypeFilter.All);
            Assert.DoesNotContain(all, e => e.Node.Name == "node_modules" || e.Node.Name == "ignored.puml");

            Assert.Single(WorkspaceScanner.FlattenVisible(scan.RootNode, expanded, "", WorkspaceFileTypeFilter.PlantUML));
            Assert.Single(WorkspaceScanner.FlattenVisible(scan.RootNode, expanded, "", WorkspaceFileTypeFilter.Bpmn));
            Assert.Single(WorkspaceScanner.FlattenVisible(scan.RootNode, expanded, "", WorkspaceFileTypeFilter.Whiteboard));
            Assert.Single(WorkspaceScanner.FlattenVisible(scan.RootNode, expanded, "", WorkspaceFileTypeFilter.Markdown));
            Assert.Single(WorkspaceScanner.FlattenVisible(scan.RootNode, expanded, "", WorkspaceFileTypeFilter.Swagger));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void GitService_HandlesErrorsAndUntrackedDiscard()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"TopographGitEdge-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        try
        {
            // Non-repo errors should return failed result cleanly
            Assert.False(GitService.Commit("msg", stageAllIfNoneStaged: false, dir).Succeeded);

            void RunGit(params string[] args)
            {
                var psi = new ProcessStartInfo("git")
                {
                    WorkingDirectory = dir,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                };
                foreach (var a in args) psi.ArgumentList.Add(a);
                using var p = Process.Start(psi)!;
                p.WaitForExit();
                Assert.Equal(0, p.ExitCode);
            }

            RunGit("init");
            RunGit("config", "user.name", "Test");
            RunGit("config", "user.email", "test@local");

            // Empty commit message rejected
            Assert.False(GitService.Commit("   ", stageAllIfNoneStaged: false, dir).Succeeded);

            // Discard untracked file deletes it
            var untracked = Path.Combine(dir, "temp.puml");
            File.WriteAllText(untracked, "@startuml\nA->B\n@enduml\n", Encoding.UTF8);
            var snap = GitService.InspectRepository(dir);
            var entry = snap.Changes.Single(c => c.RelativePath == "temp.puml");
            Assert.Equal(GitChangeStatus.Untracked, entry.EffectiveStatus);
            Assert.True(GitService.DiscardFileChanges(entry, dir).Succeeded);
            Assert.False(File.Exists(untracked));
        }
        finally
        {
            try { Directory.Delete(dir, recursive: true); } catch { }
        }
    }
}
