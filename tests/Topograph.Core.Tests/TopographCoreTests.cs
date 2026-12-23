using System.Diagnostics;
using System.Text;
using SkiaSharp;
using Topograph.Core;
using Xunit;

namespace Topograph.Core.Tests;

public class TopographCoreTests
{
    [Fact]
    public void Transcoder_EncodesAsciiAndUnicodeWithTrimOffset()
    {
        var ascii = "@startuml\nAlice -> Bob : Hello\n@enduml";
        var res1 = PlantUmlTranscoder.PrepareAndEncode(ascii);
        Assert.False(string.IsNullOrEmpty(res1.Encoded));
        Assert.Equal(0, res1.LeadingTrimmedLines);

        var unicode = """
        ' Leading comment 1

        @startuml
        Alice -> Bob : Привет #F8FAFC
        @enduml
        """;
        var res2 = PlantUmlTranscoder.PrepareAndEncode(unicode);
        Assert.False(string.IsNullOrEmpty(res2.Encoded));
        Assert.Equal(2, res2.LeadingTrimmedLines);
    }

    [Fact]
    public void TemplateStore_LoadsBuiltInsAndPersistsCustomAndOverrides()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"TopographTemplateTests-{Guid.NewGuid()}");
        Directory.CreateDirectory(tempDir);
        try
        {
            var store = new TemplateStore(Path.Combine(tempDir, "templates.json"));
            var loaded = store.LoadTemplates();
            Assert.True(loaded.Count >= 12);
            Assert.Contains(loaded, t => t.Id == "er" && t.Name == "ER Diagram");
            Assert.Contains(loaded, t => t.Id == "bpmn-process" && t.Kind == DiagramKind.Bpmn);
            Assert.Contains(loaded, t => t.Id == "markdown-doc"
                && t.Kind == DiagramKind.Markdown
                && t.Kind.FileExtension() == "md"
                && t.Kind.DocumentMode() == DiagramDocumentMode.Markdown);
            Assert.False(string.IsNullOrWhiteSpace(TemplateStore.BlankMarkdownTemplateCode));

            var custom = store.CreateCustomTemplate("Kafka Saga", DiagramKind.Sequence, "@startuml\nA -> B\n@enduml");
            var reloaded = store.LoadTemplates();
            Assert.Contains(reloaded, t => t.Id == custom.Id && t.Name == "Kafka Saga" && !t.IsBuiltIn);

            var er = reloaded.First(t => t.Id == "er");
            er.Name = "Custom ER";
            store.SaveTemplate(er);
            Assert.True(store.IsBuiltInCustomized("er"));

            store.ResetBuiltInTemplate("er");
            Assert.False(store.IsBuiltInCustomized("er"));

            store.DeleteCustomTemplate(custom.Id);
            Assert.DoesNotContain(store.LoadTemplates(), t => t.Id == custom.Id);
        }
        finally
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void ParamsSync_RoundTripsDirectivesAndMigratesLegacyMarkers()
    {
        var baseSource = "@startuml\nAlice -> Bob : Hello\n@enduml";
        var p = new DiagramParameters
        {
            Direction = LayoutDirection.LeftToRight,
            LineType = LineRoutingType.Orthogonal,
            NodeSpacing = 45,
            Theme = "blueprint",
            Shadowing = false,
            Handwritten = true,
            CanvasBackgroundColor = "#f8fafc",
            ElementBackgroundColor = "#eff6ff",
            FontName = "Segoe UI",
            FontSize = 14,
            Autonumber = true,
            HideFootbox = true,
            SequenceMessageAlign = SequenceMessageAlignment.Center,
            ParticipantPadding = 20,
            PackageStyle = PackageVisualStyle.Folder
        };

        var applied = DiagramParamsSyncEngine.Apply(p, baseSource);
        Assert.Contains(DiagramParamsSyncEngine.StartMarker, applied);
        Assert.Contains("left to right direction", applied);
        Assert.Contains("skinparam linetype ortho", applied);
        Assert.Contains("!theme blueprint", applied);
        Assert.Contains("!option handwritten true", applied);
        Assert.DoesNotContain("skinparam handwritten", applied, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("participant {", applied);
        Assert.DoesNotContain("ParticipantPadding", applied, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("BackgroundColor #F8FAFC", applied);
        Assert.Contains("autonumber", applied);

        var parsed = DiagramParamsSyncEngine.Parse(applied);
        Assert.Equal(LayoutDirection.LeftToRight, parsed.Direction);
        Assert.Equal(LineRoutingType.Orthogonal, parsed.LineType);
        Assert.Equal(45, parsed.NodeSpacing);
        Assert.Equal("blueprint", parsed.Theme);
        Assert.False(parsed.Shadowing);
        Assert.True(parsed.Handwritten);
        Assert.Equal("#F8FAFC", parsed.CanvasBackgroundColor);
        Assert.Equal("#EFF6FF", parsed.ElementBackgroundColor);
        Assert.Equal("Segoe UI", parsed.FontName);
        Assert.Equal(14, parsed.FontSize);
        Assert.True(parsed.Autonumber);
        Assert.True(parsed.HideFootbox);
        Assert.Equal(SequenceMessageAlignment.Center, parsed.SequenceMessageAlign);
        Assert.Equal(20, parsed.ParticipantPadding);
        Assert.Equal(PackageVisualStyle.Folder, parsed.PackageStyle);

        var legacySource = """
        @startuml
        ' === PlantUML Studio Parameters ===
        skinparam linetype ortho
        skinparam ParticipantPadding 20
        skinparam handwritten true
        ' === End PlantUML Studio Parameters ===
        Alice -> Bob
        @enduml
        """;
        var legacyParsed = DiagramParamsSyncEngine.Parse(legacySource);
        Assert.Equal(LineRoutingType.Orthogonal, legacyParsed.LineType);
        Assert.Equal(20, legacyParsed.ParticipantPadding);
        Assert.True(legacyParsed.Handwritten);
        var migrated = DiagramParamsSyncEngine.Apply(legacyParsed, legacySource);
        Assert.DoesNotContain("PlantUML Studio Parameters", migrated);
        Assert.DoesNotContain("skinparam ParticipantPadding", migrated, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("skinparam handwritten", migrated, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("participant {", migrated);
        Assert.Contains("!option handwritten true", migrated);
        Assert.Contains(DiagramParamsSyncEngine.StartMarker, migrated);

        var wbsSource = "@startwbs\n* Root\n** Child\n@endwbs\n";
        var wbsParams = new DiagramParameters { MindmapNodePadding = 14, MindmapNodeMargin = 10 };
        var appliedWbs = DiagramParamsSyncEngine.Apply(wbsParams, wbsSource);
        Assert.Contains("wbsDiagram {", appliedWbs);
        Assert.DoesNotContain("mindmapDiagram {", appliedWbs);
        var reparsedWbs = DiagramParamsSyncEngine.Parse(appliedWbs);
        Assert.Equal(14, reparsedWbs.MindmapNodePadding);
        Assert.Equal(10, reparsedWbs.MindmapNodeMargin);
    }

    [Fact]
    public void SyntaxHighlighter_And_Autocomplete_WorkAsExpected()
    {
        var code = "@startuml\n' comment\nparticipant \"Gateway\" as GW\nGW -> Auth : \"login\" #22D3EE\n@enduml";
        var tokens = PlantUmlSyntaxHighlighter.Tokenize(code);
        Assert.Contains(tokens, t => t.Kind == PlantUmlTokenKind.Directive);
        Assert.Contains(tokens, t => t.Kind == PlantUmlTokenKind.Comment);
        Assert.Contains(tokens, t => t.Kind == PlantUmlTokenKind.TypeKeyword);
        Assert.Contains(tokens, t => t.Kind == PlantUmlTokenKind.Arrow);
        Assert.Contains(tokens, t => t.Kind == PlantUmlTokenKind.String);
        Assert.Contains(tokens, t => t.Kind == PlantUmlTokenKind.ColorHex);

        var (_, _, themeItems) = PlantUmlAutocompleteEngine.Complete("@startuml\n!theme blue", "@startuml\n!theme blue".Length);
        Assert.Contains(themeItems, i => i.Label == "blueprint");

        var doc = "@startuml\nparticipant \"Order Service\" as OrderSvc\nOrder\n@enduml";
        int offset = doc.IndexOf("Order\n", StringComparison.Ordinal) + "Order".Length;
        var (_, _, symItems) = PlantUmlAutocompleteEngine.Complete(doc, offset);
        Assert.Contains(symItems, i => i.Label == "OrderSvc" && i.Category == CompletionCategory.Symbol);
    }

    [Fact]
    public void WorkspaceScanner_ScansFiltersAndRanksQuickOpen()
    {
        var root = Path.Combine(Path.GetTempPath(), $"TopographScanTest-{Guid.NewGuid()}");
        var sub = Path.Combine(root, "orders");
        var git = Path.Combine(root, ".git");
        Directory.CreateDirectory(sub);
        Directory.CreateDirectory(git);
        try
        {
            File.WriteAllText(Path.Combine(root, "arch.puml"), "@startuml\nA -> B\n@enduml");
            File.WriteAllText(Path.Combine(sub, "order-approval.bpmn"), TemplateStore.BlankBpmnTemplateCode);
            File.WriteAllText(Path.Combine(root, "README.md"), "# Docs");
            File.WriteAllText(Path.Combine(git, "config"), "[core]");

            var scan = WorkspaceScanner.Scan(root);
            Assert.Equal(2, scan.PlantUmlFiles);
            var flatAll = WorkspaceScanner.FlattenVisible(scan.RootNode, new HashSet<string>(), "", plantUmlOnly: false);
            Assert.DoesNotContain(flatAll, e => e.Node.Name == ".git");

            var expanded = new HashSet<string> { WorkspaceScanner.CanonicalPath(sub) };
            var flatDiagrams = WorkspaceScanner.FlattenVisible(scan.RootNode, expanded, "", plantUmlOnly: true);
            Assert.Contains(flatDiagrams, e => e.Node.Name == "arch.puml");
            Assert.Contains(flatDiagrams, e => e.Node.Name == "order-approval.bpmn");
            Assert.DoesNotContain(flatDiagrams, e => e.Node.Name == "README.md");

            var quick = WorkspaceScanner.QuickOpenMatches(scan.RootNode, "order");
            Assert.NotEmpty(quick);
            Assert.Equal("order-approval.bpmn", quick[0].Node.Name);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void DiagramSourceNavigator_And_BpmnSupport_WorkCorrectly()
    {
        var erCode = TemplateStore.FactoryBuiltIns.First(t => t.Id == "er").Code;
        var hit = new DiagramHitContext
        {
            RawSourceLine = 5,
            ClickedText = "email : varchar(255)",
            GroupTexts = ["users", "email : varchar(255)"]
        };
        var loc = DiagramSourceNavigator.Resolve(hit, erCode);
        Assert.NotNull(loc);
        Assert.True(loc!.Line >= 8);

        Assert.Equal(DiagramDocumentMode.Bpmn, BpmnSupport.DetectMode("test.xml", TemplateStore.BlankBpmnTemplateCode));
        Assert.Null(BpmnXmlValidator.Validate(TemplateStore.BlankBpmnTemplateCode));

        var badXml = "<?xml version=\"1.0\"?>\n<bpmn:definitions xmlns:bpmn=\"http://www.omg.org/spec/BPMN/20100524/MODEL\">\n<bpmn:process id=\"P1\">\n<bpmn:startEvent id=\"S1\">\n</bpmn:process>\n</bpmn:definitions>";
        var badErr = BpmnXmlValidator.Validate(badXml);
        Assert.NotNull(badErr);
        Assert.True(badErr!.Line >= 4);

        var wrongRoot = BpmnXmlValidator.Validate("<project><name>Demo</name></project>");
        Assert.NotNull(wrongRoot);
        Assert.Contains("definitions", wrongRoot!.Message);

        var bpmnProc = TemplateStore.FactoryBuiltIns.First(t => t.Id == "bpmn-process").Code;
        var line = BpmnSourceNavigator.ResolveLine("Activity_ReviewOrder", bpmnProc);
        Assert.NotNull(line);
        Assert.True(line > 5);

        // Process indexer & cross-file resolution
        var commentXml = """
        <?xml version="1.0" encoding="UTF-8"?>
        <bpmn:definitions xmlns:bpmn="http://www.omg.org/spec/BPMN/20100524/MODEL">
          <!-- <bpmn:process id="CommentedOut" name="Ignored" /> -->
          <bpmn:process id="Process_OrderApproval" name="Order &amp; Pay" isExecutable="false" />
        </bpmn:definitions>
        """;
        var extracted = BpmnProcessIndexer.ExtractProcesses(commentXml);
        Assert.Single(extracted);
        Assert.Equal("Process_OrderApproval", extracted[0].Id);
        Assert.Equal("Order & Pay", extracted[0].Name);

        var idxRoot = Path.Combine(Path.GetTempPath(), $"TopographBpmnIndex-{Guid.NewGuid()}");
        var subDir = Path.Combine(idxRoot, "sub");
        Directory.CreateDirectory(subDir);
        try
        {
            var parentFile = Path.Combine(idxRoot, "parent.bpmn");
            var childFile = Path.Combine(subDir, "child.bpmn");
            File.WriteAllText(parentFile, commentXml);
            File.WriteAllText(childFile, TemplateStore.BlankBpmnTemplateCode.Replace("id=\"Process_1\"", "id=\"Process_ChildSubflow\""));

            var scan = WorkspaceScanner.Scan(idxRoot);
            Assert.NotNull(scan.BpmnProcessIndex);
            var resolved = BpmnProcessIndexer.Resolve("Process_ChildSubflow", scan.BpmnProcessIndex);
            Assert.NotNull(resolved);
            Assert.Equal(WorkspaceScanner.CanonicalPath(childFile), resolved!.CanonicalPath);

            var tieBucket = new Dictionary<string, IReadOnlyList<BpmnProcessIndexEntry>>
            {
                ["Dup_Proc"] =
                [
                    new BpmnProcessIndexEntry("Dup_Proc", null, parentFile, WorkspaceScanner.CanonicalPath(parentFile)),
                    new BpmnProcessIndexEntry("Dup_Proc", null, Path.Combine(subDir, "local.bpmn"), WorkspaceScanner.CanonicalPath(Path.Combine(subDir, "local.bpmn")))
                ]
            };
            var localHit = BpmnProcessIndexer.Resolve("Dup_Proc", tieBucket, subDir);
            Assert.Equal("local.bpmn", Path.GetFileName(localHit?.FilePath));
        }
        finally
        {
            Directory.Delete(idxRoot, recursive: true);
        }
    }

    [Fact]
    public async Task LiveRender_HighResJpegExport_And_Cli_WorkEndToEnd()
    {
        await using var service = new PlantUmlRenderService();
        var seq = TemplateStore.FactoryBuiltIns.First(t => t.Id == "sequence").Code;

        var svgRes = await service.RenderSvgAsync(seq);
        Assert.Null(svgRes.SyntaxError);
        Assert.Contains("<svg", svgRes.SvgString);
        Assert.True(svgRes.DiagramWidth > 50 && svgRes.DiagramHeight > 50);

        var broken = "' Comment 1\n' Comment 2\n@startuml\nAlice -> Bob : OK\ninvalid_unknown_token_xyz ???\n@enduml";
        var errRes = await service.RenderSvgAsync(broken);
        Assert.NotNull(errRes.SyntaxError);
        Assert.Equal(5, errRes.SyntaxError!.Line);

        var jpeg = await service.ExportHighResJpegAsync(
            seq,
            svgRes.DiagramWidth,
            new JpegExportOptions
            {
                SizingMode = new JpegSizingMode.CustomPixelWidth(1400),
                Quality = 0.95,
                BackgroundColorHex = "#FFFFFF"
            });
        Assert.True(jpeg.JpegData.Length > 5_000);
        Assert.Equal(0xFF, jpeg.JpegData[0]);
        Assert.Equal(0xD8, jpeg.JpegData[1]);
        Assert.InRange(jpeg.PixelWidth, 1300, 1500);

        Assert.True(PlantUmlRenderService.TryReadJpegJfifDpi(jpeg.JpegData, out int xDpi, out int yDpi));
        Assert.Equal(jpeg.EffectiveDpi, xDpi);
        Assert.Equal(jpeg.EffectiveDpi, yDpi);
        using var decoded = SKBitmap.Decode(jpeg.JpegData);
        Assert.NotNull(decoded);
        Assert.Equal(jpeg.PixelWidth, decoded!.Width);
        Assert.Equal(jpeg.PixelHeight, decoded.Height);
        var corner = decoded.GetPixel(0, 0);
        Assert.True(corner.Red >= 248 && corner.Green >= 248 && corner.Blue >= 248);

        var tempDir = Path.Combine(Path.GetTempPath(), $"TopographCliTests-{Guid.NewGuid()}");
        Directory.CreateDirectory(tempDir);
        try
        {
            var pumlPath = Path.Combine(tempDir, "demo.puml");
            var pngOut = Path.Combine(tempDir, "demo.png");
            File.WriteAllText(pumlPath, "@startuml\nAlice -> Bob : Hi\n@enduml", Encoding.UTF8);

            Assert.Equal(0, await TopographCli.RunAsync(["render", "-i", pumlPath, "-o", pngOut, "--scale", "2", "--json"]));
            Assert.True(File.Exists(pngOut));
            var pngBytes = File.ReadAllBytes(pngOut);
            Assert.Equal(0x89, pngBytes[0]);

            Assert.Equal(0, await TopographCli.RunAsync(["validate", pumlPath, "--json"]));
            Assert.Equal(2, await TopographCli.RunAsync(["validate", "--code", broken, "--json"]));

            var bpmnPath = Path.Combine(tempDir, "flow.bpmn");
            File.WriteAllText(bpmnPath, TemplateStore.BlankBpmnTemplateCode, Encoding.UTF8);
            Assert.Equal(0, await TopographCli.RunAsync(["validate", bpmnPath, "--json"]));
        }
        finally
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void CompositePngToJpeg_FlattensTransparencyAndEmbedsJfifDpi()
    {
        var info = new SKImageInfo(16, 16, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var surface = SKSurface.Create(info);
        Assert.NotNull(surface);
        surface!.Canvas.Clear(SKColors.Transparent);
        using var paint = new SKPaint { Color = new SKColor(0xEF, 0x44, 0x44, 0xFF) };
        surface.Canvas.DrawRect(7, 7, 2, 2, paint);
        using var snapshot = surface.Snapshot();
        using var pngEncoded = snapshot.Encode(SKEncodedImageFormat.Png, 100);
        Assert.NotNull(pngEncoded);

        var result = PlantUmlRenderService.CompositePngToJpeg(pngEncoded!.ToArray(), 0.92, "#1E293B", 300);

        Assert.True(result.JpegData.Length > 200);
        Assert.Equal(0xFF, result.JpegData[0]);
        Assert.Equal(0xD8, result.JpegData[1]);
        Assert.Equal(16, result.PixelWidth);
        Assert.Equal(16, result.PixelHeight);
        Assert.Equal(300, result.EffectiveDpi);

        Assert.True(PlantUmlRenderService.TryReadJpegJfifDpi(result.JpegData, out int xDpi, out int yDpi));
        Assert.Equal(300, xDpi);
        Assert.Equal(300, yDpi);

        using var decoded = SKBitmap.Decode(result.JpegData);
        Assert.NotNull(decoded);
        var corner = decoded!.GetPixel(0, 0);
        Assert.InRange(corner.Red, 0x1E - 8, 0x1E + 8);
        Assert.InRange(corner.Green, 0x29 - 8, 0x29 + 8);
        Assert.InRange(corner.Blue, 0x3B - 8, 0x3B + 8);
    }

    [Fact]
    public void BpmnDiffEngine_HandlesAddedRemovedModifiedMovedAndGlobalShift()
    {
        const string baseXml = """
        <?xml version="1.0" encoding="UTF-8"?>
        <bpmn:definitions xmlns:bpmn="http://www.omg.org/spec/BPMN/20100524/MODEL"
                          xmlns:bpmndi="http://www.omg.org/spec/BPMN/20100524/DI"
                          xmlns:dc="http://www.omg.org/spec/DD/20100524/DC"
                          id="Defs_1">
          <bpmn:process id="Proc_1" isExecutable="false">
            <bpmn:startEvent id="Start_1" name="Start" />
            <bpmn:task id="Task_Keep" name="Validate Order" />
            <bpmn:task id="Task_Rename" name="Check Stock" />
            <bpmn:task id="Task_Move" name="Pack Box" />
            <bpmn:task id="Task_Old" name="Legacy Audit" />
          </bpmn:process>
          <bpmndi:BPMNDiagram id="Diag_1">
            <bpmndi:BPMNPlane id="Plane_1" bpmnElement="Proc_1">
              <bpmndi:BPMNShape id="S_Start" bpmnElement="Start_1"><dc:Bounds x="100" y="100" width="36" height="36" /></bpmndi:BPMNShape>
              <bpmndi:BPMNShape id="S_Keep" bpmnElement="Task_Keep"><dc:Bounds x="200" y="80" width="100" height="80" /></bpmndi:BPMNShape>
              <bpmndi:BPMNShape id="S_Rename" bpmnElement="Task_Rename"><dc:Bounds x="340" y="80" width="100" height="80" /></bpmndi:BPMNShape>
              <bpmndi:BPMNShape id="S_Move" bpmnElement="Task_Move"><dc:Bounds x="480" y="80" width="100" height="80" /></bpmndi:BPMNShape>
              <bpmndi:BPMNShape id="S_Old" bpmnElement="Task_Old"><dc:Bounds x="620" y="80" width="100" height="80" /></bpmndi:BPMNShape>
            </bpmndi:BPMNPlane>
          </bpmndi:BPMNDiagram>
        </bpmn:definitions>
        """;

        const string targetXml = """
        <?xml version="1.0" encoding="UTF-8"?>
        <bpmn:definitions xmlns:bpmn="http://www.omg.org/spec/BPMN/20100524/MODEL"
                          xmlns:bpmndi="http://www.omg.org/spec/BPMN/20100524/DI"
                          xmlns:dc="http://www.omg.org/spec/DD/20100524/DC"
                          id="Defs_1">
          <bpmn:process id="Proc_1" isExecutable="false">
            <bpmn:startEvent id="Start_1" name="Start" />
            <bpmn:task id="Task_Keep" name="Validate Order" />
            <bpmn:task id="Task_Rename" name="Verify Inventory" />
            <bpmn:task id="Task_Move" name="Pack Box" />
            <bpmn:serviceTask id="Task_New" name="Notify Carrier" />
          </bpmn:process>
          <bpmndi:BPMNDiagram id="Diag_1">
            <bpmndi:BPMNPlane id="Plane_1" bpmnElement="Proc_1">
              <bpmndi:BPMNShape id="S_Start" bpmnElement="Start_1"><dc:Bounds x="250" y="180" width="36" height="36" /></bpmndi:BPMNShape>
              <bpmndi:BPMNShape id="S_Keep" bpmnElement="Task_Keep"><dc:Bounds x="350" y="160" width="100" height="80" /></bpmndi:BPMNShape>
              <bpmndi:BPMNShape id="S_Rename" bpmnElement="Task_Rename"><dc:Bounds x="490" y="160" width="100" height="80" /></bpmndi:BPMNShape>
              <bpmndi:BPMNShape id="S_Move" bpmnElement="Task_Move"><dc:Bounds x="670" y="160" width="100" height="80" /></bpmndi:BPMNShape>
              <bpmndi:BPMNShape id="S_New" bpmnElement="Task_New"><dc:Bounds x="810" y="160" width="100" height="80" /></bpmndi:BPMNShape>
            </bpmndi:BPMNPlane>
          </bpmndi:BPMNDiagram>
        </bpmn:definitions>
        """;

        var report = BpmnDiffEngine.Diff(baseXml, targetXml);
        Assert.Equal(150.0, report.AlignOffsetX);
        Assert.Equal(80.0, report.AlignOffsetY);
        Assert.Equal(1, report.Counts.Added);
        Assert.Equal(1, report.Counts.Removed);
        Assert.Equal(1, report.Counts.Modified);
        Assert.Equal(1, report.Counts.Moved);
        Assert.Equal(2, report.Counts.Unchanged);

        var regenXml = baseXml.Replace("Task_Keep", "Task_Keep_Regen").Replace("Task_Old", "Task_Old_Regen");
        var regenReport = BpmnDiffEngine.Diff(baseXml, regenXml);
        Assert.Equal(0, regenReport.Counts.TotalChanges);
    }

    [Fact]
    public async Task PlantUmlDiffEngine_SynthesizesValidUnifiedGraphsAndFallsBackSafely()
    {
        const string seqBase = "@startuml\nparticipant Client\nparticipant Gateway\nClient -> Gateway : POST /orders\n@enduml";
        const string seqTarget = "@startuml\nparticipant Client\nparticipant Gateway\nparticipant Billing\nClient -> Gateway : POST /orders v2\nGateway -> Billing : Reserve\n@enduml";
        var seqMerge = PlantUmlDiffEngine.AnalyzeAndMerge(seqBase, seqTarget);
        Assert.True(seqMerge.CanUseUnifiedGraph);
        Assert.Equal(2, seqMerge.Report.Counts.Added);
        Assert.Equal(1, seqMerge.Report.Counts.Modified);

        await using var service = new PlantUmlRenderService();
        var seqRender = await service.RenderSvgAsync(seqMerge.MergedSource!);
        Assert.Null(seqRender.SyntaxError);
        Assert.Contains("<svg", seqRender.SvgString);

        const string mindmap = "@startmindmap\n* Root\n** Child\n@endmindmap";
        var mmRes = PlantUmlDiffEngine.AnalyzeAndMerge(mindmap, mindmap + "\n** Extra");
        Assert.False(mmRes.CanUseUnifiedGraph);
        Assert.Equal(CompareStrategy.PlantUmlSvgOverlay, mmRes.Report.Strategy);
        Assert.True(mmRes.Report.Counts.Added >= 1);

        const string enterpriseBase = """
        @startuml
        autonumber
        actor "Client" as Client
        participant "mfb-back" as Back
        database "Oracle" as Oracle
        database "Redis" as Redis
        == 1. Accounts ==
        Client -> Back : POST /v2/api/Accounts\n[Authorize]
        Back -> Redis : Read Cache
        Back -> Oracle : Read DB
        note over Client, Redis #FEF9C3
          Summary line 1
          Summary line 2
        end note
        @enduml
        """;
        const string enterpriseTarget = """
        @startuml
        autonumber
        actor "Client" as Client
        participant "mfb-back" as Back
        database "Oracle" as Oracle
        database "Redis" as Redis
        == 1. Accounts ==
        Client -> Back : POST /v2/api/Accounts\n[Authorize]
        Back -> Oracle : Read DB
        note over Client, Redis #FEF9C3
          Summary line 1 updated
          Summary line 2
        end note
        @enduml
        """;
        var entMerge = PlantUmlDiffEngine.AnalyzeAndMerge(enterpriseBase, enterpriseTarget);
        Assert.True(entMerge.CanUseUnifiedGraph);
        Assert.Equal(CompareStrategy.PlantUmlUnifiedGraph, entMerge.Report.Strategy);
        Assert.Equal(1, entMerge.Report.Counts.Removed);
        Assert.Equal(1, entMerge.Report.Counts.Modified);
        Assert.Equal(0, entMerge.Report.Counts.Added);
        Assert.Contains("autonumber stop", entMerge.MergedSource);
        Assert.Contains("autonumber resume", entMerge.MergedSource);
        var entRender = await service.RenderSvgAsync(entMerge.MergedSource!);
        Assert.Null(entRender.SyntaxError);
        Assert.Contains("<svg", entRender.SvgString);
    }

    [Fact]
    public void GitService_DetectsBranchChangesCommitsAndRevisionDiff()
    {
        var nonGit = Path.Combine(Path.GetTempPath(), $"TopographNonGit-{Guid.NewGuid()}");
        var repoDir = Path.Combine(Path.GetTempPath(), $"TopographGit-{Guid.NewGuid()}");
        Directory.CreateDirectory(nonGit);
        Directory.CreateDirectory(repoDir);
        try
        {
            Assert.False(GitService.InspectRepository(nonGit).IsGitRepo);

            void RunGit(params string[] args)
            {
                var psi = new ProcessStartInfo("git")
                {
                    WorkingDirectory = repoDir,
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
            RunGit("config", "user.name", "Topograph Test");
            RunGit("config", "user.email", "test@topograph.local");

            var archPath = Path.Combine(repoDir, "arch.puml");
            const string archV1 = "@startuml\nparticipant Gateway\nparticipant Auth\nGateway -> Auth : Validate\n@enduml\n";
            const string archV2 = "@startuml\nparticipant Gateway\nparticipant Auth\nparticipant Billing\nGateway -> Auth : Validate\nGateway -> Billing : Charge\n@enduml\n";
            const string archV3 = "@startuml\nparticipant Gateway\nparticipant Auth\nparticipant Billing\nGateway -> Auth : Validate\nGateway -> Billing : Capture\n@enduml\n";

            File.WriteAllText(archPath, archV1, Encoding.UTF8);
            RunGit("add", ".");
            RunGit("commit", "-m", "Initial diagram");

            File.WriteAllText(archPath, archV2, Encoding.UTF8);
            File.WriteAllText(Path.Combine(repoDir, "notes.txt"), "Notes\n", Encoding.UTF8);
            RunGit("add", ".");
            RunGit("commit", "-m", "Add Billing");

            File.WriteAllText(archPath, archV3, Encoding.UTF8);
            var untrackedPath = Path.Combine(repoDir, "draft.puml");
            File.WriteAllText(untrackedPath, "@startuml\nAlice -> Bob : Hi\n@enduml\n", Encoding.UTF8);

            var snap = GitService.InspectRepository(repoDir);
            Assert.True(snap.IsGitRepo);
            Assert.False(string.IsNullOrEmpty(snap.BranchName));
            Assert.Equal(2, snap.RecentCommits.Count);
            Assert.Equal("Add Billing", snap.RecentCommits[0].Subject);
            Assert.Equal(GitChangeStatus.Modified, snap.StatusByCanonicalPath[WorkspaceScanner.CanonicalPath(archPath)]);
            Assert.Equal(GitChangeStatus.Untracked, snap.StatusByCanonicalPath[WorkspaceScanner.CanonicalPath(untrackedPath)]);

            var history = GitService.FileCommits(archPath, snap.RepoRootPath!);
            Assert.Equal(2, history.Count);

            var files = GitService.CommitFiles(snap.RecentCommits[0].Hash, snap.RepoRootPath!);
            Assert.Contains(files, f => f.RelativePath == "arch.puml" && f.Status == GitChangeStatus.Modified);
            Assert.Contains(files, f => f.RelativePath == "notes.txt" && f.Status == GitChangeStatus.Added);

            Assert.Equal(archV2, GitService.FileContentAtRevision("HEAD", "arch.puml", snap.RepoRootPath!));
            var parent = GitService.ParentRevision(snap.RecentCommits[0].Hash, snap.RepoRootPath!);
            Assert.NotNull(parent);
            Assert.Equal(archV1, GitService.FileContentAtRevision(parent!, "arch.puml", snap.RepoRootPath!));
        }
        finally
        {
            try { Directory.Delete(nonGit, recursive: true); } catch { }
            try { Directory.Delete(repoDir, recursive: true); } catch { }
        }
    }

    [Fact]
    public void MarkdownAndSwaggerSupport_DetectsValidatesAndHighlights()
    {
        Assert.Equal(DiagramDocumentMode.Markdown, BpmnSupport.DetectMode("README.md", "# Title"));
        const string validSwagger = """
        {
          "openapi": "3.0.3",
          "info": { "title": "Orders API", "version": "1.0.0" },
          "paths": {}
        }
        """;
        Assert.Equal(DiagramDocumentMode.Swagger, BpmnSupport.DetectMode("api.json", validSwagger));
        Assert.Null(SwaggerValidator.Validate(validSwagger));

        const string invalidJson = "{\n  \"openapi\": \"3.0.3\",\n  \"broken\": \n}";
        var err = SwaggerValidator.Validate(invalidJson);
        Assert.NotNull(err);
        Assert.True(err!.Line >= 1);

        Assert.NotNull(SwaggerValidator.Validate("{\"foo\": \"bar\"}"));

        Assert.NotEmpty(MarkdownSyntaxHighlighter.Tokenize("# Heading\nSome `code` and **bold**"));
        Assert.NotEmpty(JsonSyntaxHighlighter.Tokenize(validSwagger));

        Assert.Equal(WorkspaceFileKind.Markdown, WorkspaceScanner.ClassifyFile("notes.md", false));
        Assert.Equal(WorkspaceFileKind.Swagger, WorkspaceScanner.ClassifyFile("swagger.json", false));
    }

    [Fact]
    public void GitService_WriteStageCommitBranchAndRemotePushPull()
    {
        var workDir = Path.Combine(Path.GetTempPath(), $"TopographGitWrite-{Guid.NewGuid()}");
        var bareRemote = Path.Combine(Path.GetTempPath(), $"TopographBareRemote-{Guid.NewGuid()}");
        Directory.CreateDirectory(workDir);
        Directory.CreateDirectory(bareRemote);
        try
        {
            void RunGit(string cwd, params string[] args)
            {
                var psi = new ProcessStartInfo("git")
                {
                    WorkingDirectory = cwd,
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

            RunGit(bareRemote, "init", "--bare");
            RunGit(workDir, "init");
            RunGit(workDir, "config", "user.name", "Topograph Test");
            RunGit(workDir, "config", "user.email", "test@topograph.local");
            RunGit(workDir, "remote", "add", "origin", bareRemote);

            var flowFile = Path.Combine(workDir, "flow.puml");
            File.WriteAllText(flowFile, "@startuml\nA -> B : V1\n@enduml\n", Encoding.UTF8);

            Assert.True(GitService.StageFiles(["flow.puml"], workDir).Succeeded);
            Assert.True(GitService.Commit("Initial flow", stageAllIfNoneStaged: false, workDir).Succeeded);

            var pushRes = GitService.Push(workDir, setUpstreamIfNeeded: true);
            Assert.True(pushRes.Succeeded, pushRes.DisplayMessage);

            var snap = GitService.InspectRepository(workDir);
            Assert.True(snap.HasRemote);
            Assert.True(snap.HasUpstream);
            Assert.Equal(0, snap.AheadCount);

            File.WriteAllText(flowFile, "@startuml\nA -> B : V2\n@enduml\n", Encoding.UTF8);
            var discardTarget = snap with { };
            var modSnap = GitService.InspectRepository(workDir);
            var modFile = modSnap.Changes.Single(c => c.RelativePath == "flow.puml");
            Assert.True(GitService.StageFiles(["flow.puml"], workDir).Succeeded);
            Assert.True(GitService.UnstageFiles(["flow.puml"], workDir).Succeeded);
            Assert.True(GitService.DiscardFileChanges(modFile, workDir).Succeeded);
            Assert.Contains("V1", File.ReadAllText(flowFile, Encoding.UTF8));

            Assert.True(GitService.CheckoutBranch("feature/win-test", createNew: true, workDir).Succeeded);
            Assert.Contains("feature/win-test", GitService.InspectRepository(workDir).LocalBranches);
            Assert.True(GitService.Fetch(workDir).Succeeded);
        }
        finally
        {
            try { Directory.Delete(workDir, recursive: true); } catch { }
            try { Directory.Delete(bareRemote, recursive: true); } catch { }
        }
    }

    [Fact]
    public void WhiteboardSupport_FileTypeFilters_And_FileLastCommits()
    {
        Assert.Equal(WorkspaceFileKind.Whiteboard, WorkspaceScanner.ClassifyFile("arch.drawio", false));
        Assert.Equal(WorkspaceFileKind.Whiteboard, WorkspaceScanner.ClassifyFile("notes.topograph", false));
        Assert.Equal(DiagramDocumentMode.Whiteboard, BpmnSupport.DetectMode("arch.drawio", ""));
        Assert.Equal(DiagramDocumentMode.Whiteboard, BpmnSupport.DetectMode("notes.topograph", ""));
        Assert.Equal(DiagramDocumentMode.Whiteboard, BpmnSupport.DetectMode(null, WhiteboardSupport.BlankWhiteboardXml));
        Assert.Null(WhiteboardXmlValidator.Validate(WhiteboardSupport.StarterArchitectureXml));
        Assert.NotNull(WhiteboardXmlValidator.Validate("<mxfile><broken"));
        Assert.NotNull(WhiteboardXmlValidator.Validate("<otherRoot/>"));

        var tempRoot = Path.Combine(Path.GetTempPath(), $"TopographFilterTest-{Guid.NewGuid()}");
        var pumlDir = Path.Combine(tempRoot, "puml-only");
        var wbDir = Path.Combine(tempRoot, "boards");
        var docsDir = Path.Combine(tempRoot, "docs");
        Directory.CreateDirectory(pumlDir);
        Directory.CreateDirectory(wbDir);
        Directory.CreateDirectory(docsDir);

        try
        {
            var flowPath = Path.Combine(pumlDir, "flow.puml");
            var wbPath = Path.Combine(wbDir, "sketch.drawio");
            var mdPath = Path.Combine(docsDir, "readme.md");
            File.WriteAllText(flowPath, "@startuml\nA -> B\n@enduml\n", Encoding.UTF8);
            File.WriteAllText(wbPath, WhiteboardSupport.BlankWhiteboardXml, Encoding.UTF8);
            File.WriteAllText(mdPath, "# Notes\n", Encoding.UTF8);

            var scan = WorkspaceScanner.Scan(tempRoot);
            var expanded = WorkspaceScanner.AllDirectoryPaths(scan.RootNode);

            var onlyWb = WorkspaceScanner.FlattenVisible(scan.RootNode, expanded, "", WorkspaceFileTypeFilter.Whiteboard);
            Assert.Contains(onlyWb, e => e.Node.Name == "sketch.drawio");
            Assert.DoesNotContain(onlyWb, e => e.Node.Name == "puml-only");
            Assert.DoesNotContain(onlyWb, e => e.Node.Name == "flow.puml");

            var onlyMd = WorkspaceScanner.FlattenVisible(scan.RootNode, expanded, "", WorkspaceFileTypeFilter.Markdown);
            Assert.Contains(onlyMd, e => e.Node.Name == "readme.md");
            Assert.DoesNotContain(onlyMd, e => e.Node.Name == "sketch.drawio");

            void RunGit(params string[] args)
            {
                var psi = new ProcessStartInfo("git")
                {
                    WorkingDirectory = tempRoot,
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
            RunGit("config", "user.name", "Topograph Test");
            RunGit("config", "user.email", "test@topograph.local");
            RunGit("add", "puml-only/flow.puml");
            RunGit("commit", "-m", "Add sequence flow");
            RunGit("add", "boards/sketch.drawio");
            RunGit("commit", "-m", "Add whiteboard sketch");

            var commitsByFile = GitService.FetchFileLastCommits(tempRoot, maxCommits: 50);
            Assert.Equal("Add sequence flow", commitsByFile[WorkspaceScanner.CanonicalPath(flowPath)].Subject);
            Assert.Equal("Add whiteboard sketch", commitsByFile[WorkspaceScanner.CanonicalPath(wbPath)].Subject);

            var diag = PlantUmlRenderService.GetRuntimeDiagnostics();
            Assert.False(string.IsNullOrWhiteSpace(diag.JavaPath));
            Assert.False(string.IsNullOrWhiteSpace(diag.PlantUmlJarPath));
        }
        finally
        {
            try { Directory.Delete(tempRoot, recursive: true); } catch { }
        }
    }

    [Fact]
    public void MarkdownFrontmatterParser_ParsesScalarsListsAndNestedMaps()
    {
        const string md = """
            ---
            title: "Payment Flow"
            owner: Core Team
            tags: [payments, v2]
            reviewers:
              - alice
              - bob
            meta:
              tier: 1
              region: uz
            ---
            # Body Heading
            """;

        var parsed = MarkdownFrontmatterParser.Parse(md);
        Assert.True(parsed.HasFrontmatter);
        var dict = parsed.ToDictionary();
        Assert.Equal("Payment Flow", dict["title"]);
        Assert.Equal("Core Team", dict["owner"]);
        Assert.Equal("payments, v2", dict["tags"]);
        Assert.Equal("alice, bob", dict["reviewers"]);
        Assert.Contains("tier: 1", dict["meta"]);
        Assert.Contains("# Body Heading", parsed.Body);
        Assert.Equal(12, parsed.BodyStartLine);
    }

    [Fact]
    public void WorkspaceTopology_RolesCounterpartsAndPinnedStore()
    {
        var tempRoot = Path.Combine(Path.GetTempPath(), $"TopographTopologyTests-{Guid.NewGuid():N}");
        var storePath = Path.Combine(tempRoot, "pins.json");
        Directory.CreateDirectory(Path.Combine(tempRoot, "payments", "sandbox"));
        Directory.CreateDirectory(Path.Combine(tempRoot, "common", "design-code"));
        try
        {
            var cfg = new TopographLintConfig { DesignCodePath = "common/design-code" };
            var baseline = Path.Combine(tempRoot, "payments", "flow.puml");
            var draft = Path.Combine(tempRoot, "payments", "sandbox", "flow.puml");
            var tpl = Path.Combine(tempRoot, "common", "design-code", "sequence.puml");
            File.WriteAllText(baseline, "@startuml\nA -> B\n@enduml");
            File.WriteAllText(draft, "@startuml\nA -> B\nB -> C\n@enduml");
            File.WriteAllText(tpl, "@startuml\n' === Design Code Overrides ===\n!pragma layout smetana\n' === End Design Code Overrides ===\n@enduml");

            var roleDraft = WorkspaceTopology.GetRole(draft, tempRoot, cfg);
            Assert.True(roleDraft.IsSandbox);
            Assert.Equal("payments", roleDraft.ModuleName);

            var cp = WorkspaceTopology.GetCounterpart(draft, tempRoot, cfg);
            Assert.NotNull(cp);
            Assert.True(cp!.IsSandboxToCanonical);
            Assert.True(cp.Exists);
            Assert.Equal("payments/flow.puml", cp.RelativePath);

            var resolvedTpl = WorkspaceTopology.ResolveDesignCodeTemplate("@startuml\nactor A\nA -> B\n@enduml", tempRoot, cfg);
            Assert.Equal(tpl, resolvedTpl);

            var pinned = PinnedFilesStore.TogglePin(tempRoot, draft, storePath);
            Assert.Single(pinned);
            Assert.Single(PinnedFilesStore.LoadPinnedPaths(tempRoot, storePath));
            var unpinned = PinnedFilesStore.TogglePin(tempRoot, draft, storePath);
            Assert.Empty(unpinned);
        }
        finally
        {
            try { Directory.Delete(tempRoot, recursive: true); } catch { }
        }
    }

    [Fact]
    public void DiagramParamsSyncEngine_ApplyDesignCode_PreservesBodyAndReplacesOverrides()
    {
        const string template = """
            @startuml
            ' === Topograph Parameters ===
            skinparam defaultFontName Inter
            ' === End Topograph Parameters ===
            ' === Design Code Overrides ===
            !pragma layout smetana
            ' === End Design Code Overrides ===
            A -> B : Ignored template body
            @enduml
            """;

        const string target = """
            ' Traceability comment
            @startuml
            ' === Design Code Overrides ===
            ' old override
            ' === End Design Code Overrides ===
            title Order Flow
            Alice -> Bob : Real message
            @enduml
            """;

        var merged = DiagramParamsSyncEngine.ApplyDesignCode(template, target);
        Assert.Contains("' Traceability comment", merged);
        Assert.Contains("skinparam defaultFontName Inter", merged);
        Assert.Contains("!pragma layout smetana", merged);
        Assert.Contains("title Order Flow", merged);
        Assert.Contains("Alice -> Bob : Real message", merged);
        Assert.DoesNotContain("' old override", merged);
        Assert.DoesNotContain("Ignored template body", merged);
    }

    [Fact]
    public void WorkspaceLintEngine_ExtendedRulesAndSmetanaPrecedence()
    {
        const string seqWithDb = """
            @startuml
            actor Client
            participant API
            database DB
            Client -> API : GET /orders
            API -> DB : SELECT
            @enduml
            """;
        Assert.False(WorkspaceLintEngine.RequiresSmetanaLayout(seqWithDb));

        const string classDiag = """
            @startuml
            class Order {
              +id: uuid
            }
            @enduml
            """;
        Assert.True(WorkspaceLintEngine.RequiresSmetanaLayout(classDiag));

        var tempRoot = Path.Combine(Path.GetTempPath(), $"TopographExtLint-{Guid.NewGuid():N}");
        Directory.CreateDirectory(Path.Combine(tempRoot, "db", "generated"));
        try
        {
            var cfg = new TopographLintConfig
            {
                PlantUmlRequireStandalone = true,
                PlantUmlRequireSmetanaForGraphvizDiagrams = true,
                CheckMarkdownLinks = true,
                IgnoredPaths = [".git", "db/generated"]
            };

            var puml = Path.Combine(tempRoot, "class.puml");
            File.WriteAllText(puml, "@startuml\n!include shared.puml\nclass Order\n@enduml");
            var md = Path.Combine(tempRoot, "README.md");
            File.WriteAllText(md, "# Doc\nSee [missing](./nope.md)\n```\n[ignored](./code.md)\n```");
            var gen = Path.Combine(tempRoot, "db", "generated", "auto.sql");
            File.WriteAllText(gen, "CREATE TABLE no_pk (name text);");

            var report = WorkspaceLintEngine.LintWorkspace(tempRoot, [puml, md, gen], overrideConfig: cfg);
            Assert.Contains(report.Issues, i => i.RuleId == "puml-standalone");
            Assert.Contains(report.Issues, i => i.RuleId == "puml-smetana-required");
            Assert.Contains(report.Issues, i => i.RuleId == "md-broken-link" && i.Message.Contains("nope.md"));
            Assert.DoesNotContain(report.Issues, i => i.Message.Contains("code.md"));
            Assert.DoesNotContain(report.Issues, i => i.RelativePath.Contains("db/generated"));
        }
        finally
        {
            try { Directory.Delete(tempRoot, recursive: true); } catch { }
        }
    }

    [Fact]
    public void MermaidSupport_ValidationHighlightingAndDiff()
    {
        Assert.Equal(DiagramDocumentMode.Mermaid, BpmnSupport.DetectMode("flow.mmd", string.Empty));
        Assert.Equal(DiagramDocumentMode.Mermaid, BpmnSupport.DetectMode(null, MermaidSupport.BlankFlowchart));
        Assert.Null(MermaidValidator.Validate(MermaidSupport.BlankFlowchart));
        Assert.Null(MermaidValidator.Validate(MermaidSupport.ErTemplate));
        Assert.NotNull(MermaidValidator.Validate("flowchart LR\n  subgraph A\n    X --> Y"));

        var tokens = MermaidSyntaxHighlighter.Tokenize("%% comment\nflowchart LR\n  A --> B");
        Assert.Contains(tokens, t => t.Kind == PlantUmlTokenKind.Comment);
        Assert.Contains(tokens, t => t.Kind == PlantUmlTokenKind.Keyword);
        Assert.Contains(tokens, t => t.Kind == PlantUmlTokenKind.Arrow);

        var diff = MermaidDiffEngine.Diff(
            "sequenceDiagram\n  participant A\n  A->>B: Ping",
            "sequenceDiagram\n  participant A\n  participant C\n  A->>B: Pong\n  B->>C: Notify");
        Assert.Equal(CompareStrategy.MermaidStructuralDiff, diff.Strategy);
        Assert.True(diff.Counts.Added >= 1);
        Assert.True(diff.Counts.Modified >= 1);

        var flowDiff = MermaidDiffEngine.Diff(
            "flowchart TD\n  A[Start] --> B[End]",
            "flowchart TD\n  A[Start] --> B[Process]\n  B -->|Next| C[Done]");
        Assert.True(flowDiff.Counts.Added >= 2);
        Assert.True(flowDiff.Counts.Modified >= 1);
    }

    [Fact]
    public void OpenApiToPlantUml_And_CompareReportExporter()
    {
        const string openApi = """
            {
              "openapi": "3.0.3",
              "info": { "title": "Orders API", "version": "1.2.0" },
              "paths": {
                "/orders": {
                  "get": { "tags": ["Orders"], "summary": "List orders" }
                }
              },
              "components": {
                "schemas": {
                  "Order": {
                    "required": ["id"],
                    "properties": {
                      "id": { "type": "string" },
                      "amount": { "type": "number" }
                    }
                  }
                }
              }
            }
            """;

        var puml = OpenApiToPlantUmlConverter.Convert(openApi, includeSmetana: true);
        Assert.Contains("!pragma layout smetana", puml);
        Assert.Contains("title Orders API (v1.2.0)", puml);
        Assert.Contains("GET /orders : List orders", puml);
        Assert.Contains("* id : string", puml);

        var report = MermaidDiffEngine.Diff("flowchart LR\n  A --> B", "flowchart LR\n  A --> C");
        var md = CompareReportExporter.ToMarkdown(report, "base.mmd", "draft.mmd", "CREATE TABLE t (id int PRIMARY KEY);");
        Assert.Contains("# Compare Report: base.mmd", md);
        Assert.Contains("CREATE TABLE t", md);

        var html = CompareReportExporter.ToHtml(report, "base.mmd", "draft.mmd");
        Assert.Contains("<!DOCTYPE html>", html);
        Assert.Contains("base.mmd", html);
    }

    [Fact]
    public void WorkspaceImpactEngine_FindsAllEdgeKinds()
    {
        var tempRoot = Path.Combine(Path.GetTempPath(), $"TopographImpactTests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(Path.Combine(tempRoot, "orders", "sandbox"));
        Directory.CreateDirectory(Path.Combine(tempRoot, "users"));
        try
        {
            File.WriteAllText(Path.Combine(tempRoot, "orders", "README.md"), "# Orders\nSee [flow](./flow.puml)");
            File.WriteAllText(Path.Combine(tempRoot, "orders", "flow.puml"), "@startuml\n!include ../users/shared.iuml\nA -> B\n@enduml");
            File.WriteAllText(Path.Combine(tempRoot, "orders", "sandbox", "flow.puml"), "@startuml\nA -> B\nB -> C\n@enduml");
            File.WriteAllText(Path.Combine(tempRoot, "users", "shared.iuml"), "skinparam backgroundColor #FFFFFF");
            File.WriteAllText(Path.Combine(tempRoot, "users", "users.sql"), "CREATE TABLE users (id uuid PRIMARY KEY);");
            File.WriteAllText(Path.Combine(tempRoot, "orders", "orders.sql"), "CREATE TABLE orders (id uuid PRIMARY KEY, user_id uuid REFERENCES users(id));");

            var graph = WorkspaceImpactEngine.BuildGraph(tempRoot);
            Assert.Contains(graph.Edges, e => e.Kind == WorkspaceImpactEdgeKind.MarkdownLink);
            Assert.Contains(graph.Edges, e => e.Kind == WorkspaceImpactEdgeKind.PlantUmlInclude);
            Assert.Contains(graph.Edges, e => e.Kind == WorkspaceImpactEdgeKind.SandboxOverride);
            Assert.Contains(graph.Edges, e => e.Kind == WorkspaceImpactEdgeKind.SqlForeignKey);

            var sub = graph.Neighborhood("orders/flow.puml", maxHops: 1);
            Assert.True(sub.Nodes.Count >= 3);
        }
        finally
        {
            try { Directory.Delete(tempRoot, recursive: true); } catch { }
        }
    }

    [Fact]
    public async Task GitService_PromoteAndProvenance_And_McpServer_And_Cli()
    {
        var tempRoot = Path.Combine(Path.GetTempPath(), $"TopographPromoteMcp-{Guid.NewGuid():N}");
        Directory.CreateDirectory(Path.Combine(tempRoot, "payments", "sandbox"));
        try
        {
            static void RunGit(string cwd, params string[] args)
            {
                var psi = new ProcessStartInfo("git")
                {
                    WorkingDirectory = cwd,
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

            RunGit(tempRoot, "init");
            RunGit(tempRoot, "config", "user.name", "Topograph Test");
            RunGit(tempRoot, "config", "user.email", "test@topograph.local");

            var baseFile = Path.Combine(tempRoot, "payments", "flow.puml");
            var draftFile = Path.Combine(tempRoot, "payments", "sandbox", "flow.puml");
            File.WriteAllText(baseFile, "@startuml\nA -> B : v1\n@enduml");
            RunGit(tempRoot, "add", ".");
            RunGit(tempRoot, "commit", "-m", "Initial baseline");

            File.WriteAllText(draftFile, "@startuml\nA -> B : v2\n@enduml");
            RunGit(tempRoot, "add", ".");
            RunGit(tempRoot, "commit", "-m", "Draft v2 in sandbox");

            var promo = GitService.PromoteSandboxFiles([draftFile], tempRoot, "sandbox", "update flow v2", createCommit: true);
            Assert.Single(promo.PromotedFiles);
            Assert.False(File.Exists(draftFile));
            Assert.True(Directory.Exists(Path.Combine(tempRoot, "payments", "sandbox")));
            Assert.Contains("v2", File.ReadAllText(baseFile));
            Assert.False(string.IsNullOrEmpty(promo.CommitHash));
            Assert.Equal("promote(payments): update flow v2", promo.CommitSubject);

            var prov = GitService.FileProvenance(baseFile, tempRoot);
            Assert.NotNull(prov);
            Assert.True(prov!.IsPromotedAhead);
            Assert.Equal("payments/sandbox/flow.puml", prov.LatestCommit!.PromotedFrom);

            // MCP Server unit checks
            await using var server = new TopographMcpServer();
            Assert.Null(await server.HandleJsonLineAsync("""{"jsonrpc":"2.0","method":"notifications/initialized"}"""));

            var initResp = await server.HandleJsonLineAsync("""{"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":"2024-11-05"}}""");
            Assert.NotNull(initResp);
            Assert.Contains("topograph", initResp);

            var listResp = await server.HandleJsonLineAsync("""{"jsonrpc":"2.0","id":2,"method":"tools/list"}""");
            Assert.NotNull(listResp);
            Assert.Contains("topograph_workspace_catalog", listResp);
            Assert.Contains("topograph_openapi_to_puml", listResp);
            Assert.Contains("topograph_impact_map", listResp);

            var wsJson = System.Text.Json.JsonSerializer.Serialize(tempRoot);
            var catResp = await server.HandleJsonLineAsync("{\"jsonrpc\":\"2.0\",\"id\":3,\"method\":\"tools/call\",\"params\":{\"name\":\"topograph_workspace_catalog\",\"arguments\":{\"workspace_path\":" + wsJson + "}}}");
            Assert.NotNull(catResp);
            Assert.Contains("payments", catResp);

            // CLI Mermaid validate + impact + provenance
            var mmdFile = Path.Combine(tempRoot, "test.mmd");
            File.WriteAllText(mmdFile, MermaidSupport.BlankFlowchart);
            Assert.Equal(0, await TopographCli.RunAsync(["validate", mmdFile, "--json"]));
            Assert.Equal(0, await TopographCli.RunAsync(["impact", tempRoot, "--json"]));
            Assert.Equal(0, await TopographCli.RunAsync(["provenance", baseFile, "--workspace", tempRoot, "--json"]));
        }
        finally
        {
            try { Directory.Delete(tempRoot, recursive: true); } catch { }
        }
    }
}
