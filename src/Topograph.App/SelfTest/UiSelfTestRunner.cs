using System.Diagnostics;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using Topograph.App.Theme;
using Topograph.App.ViewModels;
using Topograph.App.Windows;
using Topograph.Core;

namespace Topograph.App.SelfTest;

internal static class UiSelfTestRunner
{
    private sealed record CheckResult(string Name, bool Passed, string Detail);

    private static readonly byte[] OnePixelPng = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+ip1sAAAAASUVORK5CYII=");

    public static async Task<int> RunAsync(string? reportPath, List<string> unhandledErrors)
    {
        var started = Stopwatch.StartNew();
        var results = new List<CheckResult>();
        var tempRoot = Path.Combine(Path.GetTempPath(), $"TopographUiSelfTest-{Guid.NewGuid():N}");
        var workspaceDir = Path.Combine(tempRoot, "workspace");
        var subDir = Path.Combine(workspaceDir, "sub");
        var cfgDir = Path.Combine(tempRoot, "config");
        var outDir = Path.Combine(tempRoot, "exports");
        Directory.CreateDirectory(subDir);
        Directory.CreateDirectory(cfgDir);
        Directory.CreateDirectory(outDir);

        var settingsPath = Path.Combine(cfgDir, "settings.json");
        var templatesPath = Path.Combine(cfgDir, "templates.json");

        MainWindow? window = null;
        StudioViewModel? vm = null;

        using var hardTimeoutCts = new CancellationTokenSource(TimeSpan.FromSeconds(120));

        var logPath = !string.IsNullOrWhiteSpace(reportPath) ? reportPath + ".live.log" : null;
        void LogLive(string msg)
        {
            if (logPath is null) return;
            try
            {
                var rdir = Path.GetDirectoryName(Path.GetFullPath(logPath));
                if (!string.IsNullOrEmpty(rdir)) Directory.CreateDirectory(rdir);
                File.AppendAllText(logPath, $"[{started.Elapsed.TotalSeconds,5:F1}s] {msg}\r\n");
            }
            catch { }
        }
        if (logPath is not null) { try { File.Delete(logPath); } catch { } }

        void Pass(string name, string detail) { results.Add(new CheckResult(name, true, detail)); LogLive($"[PASS] {name}: {detail}"); }
        void Fail(string name, string detail) { results.Add(new CheckResult(name, false, detail)); LogLive($"[FAIL] {name}: {detail}"); }

        async Task RunSection(string name, Func<Task<string>> body)
        {
            if (hardTimeoutCts.IsCancellationRequested)
            {
                Fail(name, "Skipped due to overall 120s timeout");
                return;
            }
            LogLive($"[START] {name}");
            try
            {
                var detail = await body();
                Pass(name, detail);
            }
            catch (Exception ex)
            {
                Fail(name, $"{ex.GetType().Name}: {ex.Message}");
            }
        }

        try
        {
            // Seed workspace files and git repo
            var archPath = Path.Combine(workspaceDir, "arch.puml");
            var includePath = Path.Combine(workspaceDir, "common.iuml");
            var parentBpmnPath = Path.Combine(workspaceDir, "parent.bpmn");
            var parentBpmnV2Path = Path.Combine(workspaceDir, "parent-v2.bpmn");
            var childBpmnPath = Path.Combine(subDir, "child.bpmn");
            var boardPath = Path.Combine(workspaceDir, "board.drawio");
            var mdPath = Path.Combine(workspaceDir, "guide.md");
            var pngPath = Path.Combine(workspaceDir, "pixel.png");
            var swaggerJsonPath = Path.Combine(workspaceDir, "swagger.json");
            var openapiYamlPath = Path.Combine(workspaceDir, "openapi.yaml");
            var notesPath = Path.Combine(workspaceDir, "notes.txt");
            var sqlInitPath = Path.Combine(workspaceDir, "commerce.sql");
            var dbmlInitPath = Path.Combine(workspaceDir, "commerce.dbml");

            const string includeCode = "skinparam defaultFontName Segoe UI\n";
            const string archCode = """
                @startuml
                !include common.iuml
                participant "Client" as Client
                participant "Gateway" as Gateway
                Client -> Gateway : GET /health
                @enduml
                """;
            const string parentBpmnXml = """
                <?xml version="1.0" encoding="UTF-8"?>
                <bpmn:definitions xmlns:bpmn="http://www.omg.org/spec/BPMN/20100524/MODEL"
                                  xmlns:bpmndi="http://www.omg.org/spec/BPMN/20100524/DI"
                                  xmlns:dc="http://www.omg.org/spec/DD/20100524/DC"
                                  xmlns:di="http://www.omg.org/spec/DD/20100524/DI"
                                  id="Defs_Parent" targetNamespace="http://topograph.local/bpmn">
                  <bpmn:process id="Process_Parent" name="Parent Flow" isExecutable="false">
                    <bpmn:startEvent id="Start_1" name="Start">
                      <bpmn:outgoing>Flow_1</bpmn:outgoing>
                    </bpmn:startEvent>
                    <bpmn:callActivity id="Call_Child" name="Invoke Child" calledElement="Process_Child">
                      <bpmn:incoming>Flow_1</bpmn:incoming>
                      <bpmn:outgoing>Flow_2</bpmn:outgoing>
                    </bpmn:callActivity>
                    <bpmn:endEvent id="End_1" name="Done">
                      <bpmn:incoming>Flow_2</bpmn:incoming>
                    </bpmn:endEvent>
                    <bpmn:sequenceFlow id="Flow_1" sourceRef="Start_1" targetRef="Call_Child" />
                    <bpmn:sequenceFlow id="Flow_2" sourceRef="Call_Child" targetRef="End_1" />
                  </bpmn:process>
                  <bpmndi:BPMNDiagram id="Diag_Parent">
                    <bpmndi:BPMNPlane id="Plane_Parent" bpmnElement="Process_Parent">
                      <bpmndi:BPMNShape id="Shape_Start" bpmnElement="Start_1"><dc:Bounds x="100" y="100" width="36" height="36" /></bpmndi:BPMNShape>
                      <bpmndi:BPMNShape id="Shape_Call" bpmnElement="Call_Child"><dc:Bounds x="200" y="78" width="120" height="80" /></bpmndi:BPMNShape>
                      <bpmndi:BPMNShape id="Shape_End" bpmnElement="End_1"><dc:Bounds x="380" y="100" width="36" height="36" /></bpmndi:BPMNShape>
                      <bpmndi:BPMNEdge id="Edge_1" bpmnElement="Flow_1"><di:waypoint x="136" y="118" /><di:waypoint x="200" y="118" /></bpmndi:BPMNEdge>
                      <bpmndi:BPMNEdge id="Edge_2" bpmnElement="Flow_2"><di:waypoint x="320" y="118" /><di:waypoint x="380" y="118" /></bpmndi:BPMNEdge>
                    </bpmndi:BPMNPlane>
                  </bpmndi:BPMNDiagram>
                </bpmn:definitions>
                """;
            var parentBpmnV2Xml = parentBpmnXml
                .Replace("Invoke Child", "Invoke Child v2")
                .Replace("</bpmn:process>", "  <bpmn:task id=\"Task_Audit\" name=\"Audit\" />\n  </bpmn:process>");
            var childBpmnXml = TemplateStore.BlankBpmnTemplateCode.Replace("id=\"Process_1\"", "id=\"Process_Child\"");
            const string mdContent = """
                # Topograph Self-Test Guide

                This **Markdown** document verifies offline rendering with a local image.

                ```csharp
                var ok = true;
                ```

                ![Pixel](pixel.png)
                """;
            const string swaggerJson = """
                {
                  "openapi": "3.0.3",
                  "info": { "title": "Topograph Test API", "version": "1.0.0" },
                  "paths": {
                    "/health": {
                      "get": { "summary": "Health check", "responses": { "200": { "description": "OK" } } }
                    },
                    "/orders": {
                      "post": { "summary": "Create order", "responses": { "201": { "description": "Created" } } }
                    }
                  }
                }
                """;
            const string openapiYaml = """
                openapi: 3.0.3
                info:
                  title: YAML Test API
                  version: 1.0.0
                paths:
                  /ping:
                    get:
                      summary: Ping
                      responses:
                        '200':
                          description: Pong
                """;

            File.WriteAllText(includePath, includeCode, Encoding.UTF8);
            File.WriteAllText(archPath, archCode, Encoding.UTF8);
            File.WriteAllText(parentBpmnPath, parentBpmnXml, Encoding.UTF8);
            File.WriteAllText(parentBpmnV2Path, parentBpmnV2Xml, Encoding.UTF8);
            File.WriteAllText(childBpmnPath, childBpmnXml, Encoding.UTF8);
            File.WriteAllText(boardPath, WhiteboardSupport.StarterArchitectureXml, Encoding.UTF8);
            File.WriteAllText(mdPath, mdContent, Encoding.UTF8);
            File.WriteAllBytes(pngPath, OnePixelPng);
            File.WriteAllText(swaggerJsonPath, swaggerJson, Encoding.UTF8);
            File.WriteAllText(openapiYamlPath, openapiYaml, Encoding.UTF8);
            File.WriteAllText(notesPath, "Plain text note\n", Encoding.UTF8);
            File.WriteAllText(sqlInitPath, SqlDdlSupport.StarterEcommerceSqlDdl, Encoding.UTF8);
            File.WriteAllText(dbmlInitPath, SqlDdlSupport.StarterEcommerceDbml, Encoding.UTF8);
            File.WriteAllText(Path.Combine(workspaceDir, "config.json"), JsonDataSupport.StarterJson, Encoding.UTF8);
            File.WriteAllText(Path.Combine(workspaceDir, "flow.mmd"), MermaidSupport.BlankFlowchart, Encoding.UTF8);

            // Init git repo with initial commit so Extended view + Git Compare work
            RunGit(workspaceDir, "init");
            RunGit(workspaceDir, "config", "user.name", "Topograph SelfTest");
            RunGit(workspaceDir, "config", "user.email", "selftest@topograph.local");
            RunGit(workspaceDir, "add", ".");
            RunGit(workspaceDir, "commit", "-m", "Initial self-test workspace");

            // Launch app window with isolated settings/templates
            vm = new StudioViewModel(settingsPath, templatesPath);
            vm.ConfirmActionRequested += (_, _) => true;
            vm.SaveBeforeDiscardRequested += (_, _) => false;
            window = new MainWindow(null, vm)
            {
                SuppressDirtyClosePrompt = true,
                SuppressModalDialogs = true
            };
            Application.Current.MainWindow = window;
            window.Show();
            await PumpDispatcherAsync(250);

            var diag = PlantUmlRenderService.GetRuntimeDiagnostics();

            // 1. Startup & Welcome Start
            await RunSection("1. Startup & Welcome Start", async () =>
            {
                AssertTrue(window.IsLoaded, "MainWindow did not load");
                AssertTrue(!vm.HasActiveDocument, "Expected no active document on start");
                AssertTrue(window.WelcomeStartControl.Visibility == Visibility.Visible, "Welcome Start control not visible");
                await PumpDispatcherAsync(50);
                return $"Welcome visible; java={diag.JavaPath ?? "MISSING"}, jar={diag.PlantUmlJarPath ?? "MISSING"}, dot={diag.GraphvizDotPath ?? "MISSING"}";
            });

            // 2. Themes & Settings
            await RunSection("2. Themes & Settings", async () =>
            {
                vm.SetAppearanceTheme(StudioAppearanceTheme.Light);
                await PumpDispatcherAsync(80);
                var lightBg = BrushColor(Application.Current.Resources["WindowBgBrush"]);

                vm.SetAppearanceTheme(StudioAppearanceTheme.Dark);
                await PumpDispatcherAsync(80);
                var darkBg = BrushColor(Application.Current.Resources["WindowBgBrush"]);

                AssertTrue(lightBg != darkBg && lightBg != "null" && darkBg != "null", $"Light and Dark WindowBgBrush invalid/matched (light={lightBg}, dark={darkBg})");

                vm.SetAppearanceTheme(StudioAppearanceTheme.System);
                await PumpDispatcherAsync(80);

                var dlg = new SettingsWindow(vm) { Owner = window };
                dlg.Show();
                await PumpDispatcherAsync(100);
                dlg.Close();
                return $"Theme switch OK (light={lightBg}, dark={darkBg}); SettingsWindow opened/closed";
            });

            // 3. Workspace Explorer & Filters
            await RunSection("3. Workspace Explorer & Filters", async () =>
            {
                vm.OpenFolder(workspaceDir, autoSelectFirstDiagramIfCleanUntitled: false);
                await WaitUntilAsync(() => vm.WorkspaceScanResult is not null && vm.IsGitRepository, TimeSpan.FromSeconds(10), "Workspace scan / git inspect");

                AssertTrue(vm.WorkspaceScanResult!.TotalFiles >= 10, $"Expected >=10 files, got {vm.WorkspaceScanResult.TotalFiles}");
                vm.ExplorerViewMode = ExplorerViewMode.Extended;
                await PumpDispatcherAsync(80);
                AssertTrue(vm.ExplorerViewMode == ExplorerViewMode.Extended, "Extended mode not set");
                vm.ExplorerViewMode = ExplorerViewMode.Compact;
                await PumpDispatcherAsync(60);

                foreach (var filter in Enum.GetValues<WorkspaceFileTypeFilter>())
                {
                    vm.ExplorerFileTypeFilter = filter;
                    await PumpDispatcherAsync(40);
                    AssertTrue(vm.VisibleWorkspaceEntries.Count > 0 || filter == WorkspaceFileTypeFilter.All,
                        $"Expected entries for filter {filter}, got {vm.VisibleWorkspaceEntries.Count}");
                }
                vm.ExplorerFileTypeFilter = WorkspaceFileTypeFilter.All;
                vm.SidebarSearchQuery = "swagger";
                await PumpDispatcherAsync(60);
                AssertTrue(vm.VisibleWorkspaceEntries.Any(e => e.Node.Name == "swagger.json"), "Search 'swagger' did not match swagger.json");
                vm.SidebarSearchQuery = string.Empty;
                await PumpDispatcherAsync(40);

                vm.OpenFile(childBpmnPath);
                await PumpDispatcherAsync(60);
                vm.LocateActiveFileInSidebar();
                await PumpDispatcherAsync(60);
                AssertTrue(vm.FocusedTreeEntryId is not null, "LocateActiveFileInSidebar did not focus entry");
                return $"Scan={vm.WorkspaceScanResult.TotalFiles} files; all {Enum.GetValues<WorkspaceFileTypeFilter>().Length} filters, search, Extended/Compact, locate OK";
            });

            // 4. Open Editors, Tabs, Unsaved Buffers & Quick Open
            await RunSection("4. Open Editors, Buffers & Quick Open", async () =>
            {
                vm.CloseAllOpenEditors();
                await PumpDispatcherAsync(40);
                vm.OpenFile(archPath, asPreview: true);
                await PumpDispatcherAsync(40);
                var previewItem = vm.OpenEditorsList.Single(e => e.FilePath == archPath);
                AssertTrue(previewItem.IsPreview, "Expected arch.puml to open as preview tab");
                vm.PinOpenEditor(previewItem);
                await PumpDispatcherAsync(40);
                AssertTrue(!vm.OpenEditorsList.Single(e => e.FilePath == archPath).IsPreview, "Expected pinned tab");

                const string marker = "\n' UNSAVED_BUFFER_TEST\n";
                vm.UpdateCodeFromEditor(archCode + marker);
                await PumpDispatcherAsync(40);
                AssertTrue(vm.IsDirty, "Expected arch.puml dirty after edit");

                vm.OpenFile(mdPath);
                await PumpDispatcherAsync(40);
                vm.OpenFile(notesPath);
                await PumpDispatcherAsync(40);

                var archItem = vm.OpenEditorsList.Single(e => e.FilePath == archPath);
                vm.SelectOpenEditor(archItem);
                await PumpDispatcherAsync(40);
                AssertTrue(vm.SourceCode.Contains("UNSAVED_BUFFER_TEST", StringComparison.Ordinal), "Unsaved buffer lost on tab switch");

                var savedAll = vm.SaveAllDocuments();
                AssertTrue(savedAll && !vm.IsDirty, "SaveAllDocuments failed");

                // Restore original arch.puml on disk for clean compare/git tests
                vm.UpdateCodeFromEditor(archCode);
                AssertTrue(vm.SaveDocument(), "Restore arch.puml save failed");

                vm.CloseOpenEditorsToRight(archItem);
                await PumpDispatcherAsync(40);
                AssertTrue(vm.OpenEditorsList.Count == 1, $"Expected 1 editor after CloseOpenEditorsToRight, got {vm.OpenEditorsList.Count}");

                var quickOpen = new QuickOpenWindow(vm) { Owner = window };
                quickOpen.Show();
                await PumpDispatcherAsync(100);
                quickOpen.Close();

                vm.CloseAllOpenEditors();
                AssertTrue(vm.OpenEditorsList.Count == 0, "CloseAllOpenEditors left tabs");
                return "Preview/pin tabs, unsaved buffer preservation, SaveAll, CloseRight, CloseAll, QuickOpen OK";
            });

            // 5. PlantUML Live Render, Inspector, Go to Code, Error View & Export
            await RunSection("5. PlantUML Render, Inspector & Export", async () =>
            {
                vm.OpenFile(archPath);
                await PumpDispatcherAsync(150);

                // Bidirectional Inspector sync
                var p = vm.Params.Clone();
                p.Direction = LayoutDirection.LeftToRight;
                p.LineType = LineRoutingType.Orthogonal;
                p.Theme = "blueprint";
                p.Autonumber = true;
                vm.UpdateParamsFromInspector(p);
                await PumpDispatcherAsync(80);
                AssertTrue(vm.SourceCode.Contains("left to right direction", StringComparison.OrdinalIgnoreCase), "Inspector sync missing direction");
                AssertTrue(vm.SourceCode.Contains("!theme blueprint", StringComparison.OrdinalIgnoreCase), "Inspector sync missing theme");
                AssertTrue(vm.SourceCode.Contains("autonumber", StringComparison.OrdinalIgnoreCase), "Inspector sync missing autonumber");

                var hit = vm.ResolveDiagramHit(new DiagramHitContext { RawSourceLine = 4, ClickedText = "Gateway", GroupTexts = ["Gateway"] });
                AssertTrue(hit is not null, "ResolveDiagramHit returned null");

                // Restore clean arch.puml
                vm.UpdateCodeFromEditor(archCode);
                AssertTrue(vm.SaveDocument(), "Save clean arch.puml failed");

                bool hasRuntime = !string.IsNullOrWhiteSpace(diag.JavaPath) && !string.IsNullOrWhiteSpace(diag.PlantUmlJarPath);
                if (!hasRuntime)
                {
                    await WaitUntilAsync(() => vm.EngineErrorMessage is not null, TimeSpan.FromSeconds(6), "Missing runtime message");
                    return "Inspector sync + ResolveDiagramHit OK; live SVG/export SKIPPED (Java/plantuml.jar not installed)";
                }

                await WaitUntilAsync(() => !vm.IsRendering && vm.DiagramPixelWidth > 0 && vm.DisplayedSvg.Contains("<svg", StringComparison.OrdinalIgnoreCase),
                    TimeSpan.FromSeconds(25), "PlantUML live SVG render");
                AssertTrue(window.PlantUmlPreviewControl.Visibility == Visibility.Visible, "PlantUML preview not visible");

                // Syntax error + raw error diagram toggle + recovery
                vm.UpdateCodeFromEditor("@startuml\nAlice -> Bob : OK\nunknown_bad_token_xyz ???\n@enduml");
                await WaitUntilAsync(() => !vm.IsRendering && vm.SyntaxError is not null, TimeSpan.FromSeconds(15), "PlantUML syntax error detection");
                vm.ShowRawErrorDiagram = true;
                await PumpDispatcherAsync(60);
                vm.ShowRawErrorDiagram = false;
                vm.UpdateCodeFromEditor(archCode);
                await WaitUntilAsync(() => !vm.IsRendering && vm.SyntaxError is null && vm.DiagramPixelWidth > 0, TimeSpan.FromSeconds(15), "PlantUML recovery render");
                vm.SaveDocument();

                var jpegRes = await vm.ExportCurrentDiagramJpegAsync(new JpegExportOptions
                {
                    SizingMode = new JpegSizingMode.CustomPixelWidth(1000),
                    Quality = 0.92,
                    BackgroundColorHex = "#FFFFFF"
                });
                AssertTrue(jpegRes.JpegData.Length > 2000 && jpegRes.JpegData[0] == 0xFF && jpegRes.JpegData[1] == 0xD8, "Invalid JPEG export");

                await using var renderSvc = new PlantUmlRenderService();
                var pngBytes = await renderSvc.ExportPngAsync(archCode, vm.DiagramPixelWidth, scaleMultiplier: 2.0, documentPath: archPath);
                AssertTrue(IsPngHeader(pngBytes), "Invalid PNG export");
                var svgBytes = await renderSvc.ExportSvgAsync(archCode, documentPath: archPath);
                AssertTrue(Encoding.UTF8.GetString(svgBytes).Contains("<svg", StringComparison.OrdinalIgnoreCase), "Invalid SVG export");
                return $"Live SVG {vm.DiagramPixelWidth}x{vm.DiagramPixelHeight}, syntax error toggle, Inspector sync, JPEG/PNG/SVG exports OK";
            });

            // 6. BPMN 2.0 Live WebView2 Canvas, Simulation, CallActivity Drill-Down & Export
            await RunSection("6. BPMN 2.0 WebView2, Sim & CallActivity", async () =>
            {
                vm.OpenFile(parentBpmnPath);
                await WaitUntilAsync(() => vm.DocumentMode == DiagramDocumentMode.Bpmn && vm.BpmnElementCount > 0 && vm.DiagramPixelWidth > 0,
                    TimeSpan.FromSeconds(25), "BPMN WebView2 modeler render");
                AssertTrue(window.BpmnPreviewControl.Visibility == Visibility.Visible, "BPMN preview not visible");

                vm.ToggleBpmnSimulation();
                await PumpDispatcherAsync(300);
                vm.ResetBpmnSimulation();
                await PumpDispatcherAsync(200);
                vm.ToggleBpmnSimulation();
                await PumpDispatcherAsync(200);

                var (svg, sw, sh) = await window.BpmnPreviewControl.ExportSvgAsync();
                AssertTrue(svg.Contains("<svg", StringComparison.OrdinalIgnoreCase) && sw > 0 && sh > 0, "BPMN ExportSvgAsync invalid");
                var png = await window.BpmnPreviewControl.RasterizePngAsync(600, 400, "#FFFFFF");
                AssertTrue(IsPngHeader(png), "BPMN RasterizePngAsync did not return PNG");

                vm.OpenCalledBpmnProcess("Process_Child", "Call_Child", "Invoke Child");
                await WaitUntilAsync(() => vm.CurrentFilePath is not null && Path.GetFileName(vm.CurrentFilePath) == "child.bpmn",
                    TimeSpan.FromSeconds(10), "CallActivity drill-down");
                AssertTrue(vm.CanNavigateBack, "Expected CanNavigateBack after drill-down");
                vm.NavigateBack();
                await WaitUntilAsync(() => vm.CurrentFilePath is not null && Path.GetFileName(vm.CurrentFilePath) == "parent.bpmn",
                    TimeSpan.FromSeconds(10), "NavigateBack to parent.bpmn");
                AssertTrue(vm.CanNavigateForward, "Expected CanNavigateForward after NavigateBack");
                vm.NavigateForward();
                await WaitUntilAsync(() => vm.CurrentFilePath is not null && Path.GetFileName(vm.CurrentFilePath) == "child.bpmn",
                    TimeSpan.FromSeconds(10), "NavigateForward to child.bpmn");
                return $"BPMN rendered ({vm.BpmnElementCount} elements, {vm.DiagramPixelWidth}x{vm.DiagramPixelHeight}), Sim, SVG/PNG export, CallActivity back/fwd OK";
            });

            // 7. draw.io Whiteboard Live WebView2 Canvas & Export
            await RunSection("7. Whiteboard WebView2 & Export", async () =>
            {
                vm.OpenFile(boardPath);
                await WaitUntilAsync(() => vm.DocumentMode == DiagramDocumentMode.Whiteboard && vm.WhiteboardElementCount > 0 && vm.DiagramPixelWidth > 0,
                    TimeSpan.FromSeconds(25), "Whiteboard WebView2 render");
                AssertTrue(window.WhiteboardPreviewControl.Visibility == Visibility.Visible, "Whiteboard preview not visible");

                vm.WhiteboardSnapToGrid = !vm.WhiteboardSnapToGrid;
                vm.CanvasBackdrop = CanvasBackdrop.Dark;
                await PumpDispatcherAsync(200);
                vm.CanvasBackdrop = CanvasBackdrop.Light;
                await PumpDispatcherAsync(200);
                vm.CanvasBackdrop = CanvasBackdrop.Grid;
                vm.WhiteboardSnapToGrid = true;
                await PumpDispatcherAsync(200);

                var (svg, sw, sh) = await window.WhiteboardPreviewControl.ExportSvgAsync();
                AssertTrue(svg.Contains("<svg", StringComparison.OrdinalIgnoreCase) && sw > 0 && sh > 0, "Whiteboard ExportSvgAsync invalid");
                var png = await window.WhiteboardPreviewControl.RasterizePngAsync(600, 400, "#FFFFFF");
                AssertTrue(IsPngHeader(png), "Whiteboard RasterizePngAsync did not return PNG");
                return $"Whiteboard rendered ({vm.WhiteboardElementCount} elements, {vm.DiagramPixelWidth}x{vm.DiagramPixelHeight}), snap/backdrop, SVG/PNG export OK";
            });

            // 8. Markdown Live WebView2 Reader
            await RunSection("8. Markdown WebView2 Reader", async () =>
            {
                vm.OpenFile(mdPath);
                await WaitUntilAsync(() => vm.DocumentMode == DiagramDocumentMode.Markdown && vm.MarkdownWordCount > 0,
                    TimeSpan.FromSeconds(25), "Markdown WebView2 render");
                AssertTrue(window.MarkdownPreviewControl.Visibility == Visibility.Visible, "Markdown preview not visible");
                vm.ZoomIn();
                vm.CanvasBackdrop = CanvasBackdrop.Dark;
                await PumpDispatcherAsync(150);
                vm.ResetZoom();
                vm.CanvasBackdrop = CanvasBackdrop.Grid;
                await PumpDispatcherAsync(100);
                return $"Markdown rendered ({vm.MarkdownWordCount} words), zoom & backdrop OK";
            });

            // 9. Swagger / OpenAPI Live WebView2 Reader (JSON + YAML + Error)
            await RunSection("9. Swagger/OpenAPI WebView2 Reader", async () =>
            {
                vm.OpenFile(swaggerJsonPath);
                await WaitUntilAsync(() => vm.DocumentMode == DiagramDocumentMode.Swagger && vm.SwaggerEndpointCount >= 2 && vm.SwaggerSpecTitle == "Topograph Test API",
                    TimeSpan.FromSeconds(25), "Swagger JSON WebView2 render");
                AssertTrue(window.SwaggerPreviewControl.Visibility == Visibility.Visible, "Swagger preview not visible");

                vm.OpenFile(openapiYamlPath);
                try
                {
                    await WaitUntilAsync(() => vm.DocumentMode == DiagramDocumentMode.Swagger && vm.SwaggerEndpointCount >= 1 && vm.SwaggerSpecTitle == "YAML Test API",
                        TimeSpan.FromSeconds(10), "OpenAPI YAML WebView2 render");
                }
                catch (TimeoutException)
                {
                    throw new TimeoutException($"OpenAPI YAML WebView2 render timed out (mode={vm.DocumentMode}, eps={vm.SwaggerEndpointCount}, title='{vm.SwaggerSpecTitle}', err='{vm.SyntaxError?.Message}')");
                }

                vm.UpdateCodeFromEditor("{\n  \"openapi\": \"3.0.3\",\n  \"broken\": \n}");
                await WaitUntilAsync(() => vm.SyntaxError is not null, TimeSpan.FromSeconds(10), "Swagger malformed JSON error detection");
                vm.UpdateCodeFromEditor(openapiYaml);
                await WaitUntilAsync(() => vm.SyntaxError is null && vm.SwaggerEndpointCount >= 1, TimeSpan.FromSeconds(15), "Swagger recovery");
                return $"JSON (title='Topograph Test API', 2+ eps), YAML (1+ ep), malformed JSON error & recovery OK";
            });

            // 10. Compare Mode Live WebView2 (BPMN + PlantUML)
            await RunSection("10. Compare Mode WebView2", async () =>
            {
                vm.OpenFile(parentBpmnPath);
                await WaitUntilAsync(() => vm.DocumentMode == DiagramDocumentMode.Bpmn, TimeSpan.FromSeconds(10), "Open parent.bpmn for compare");
                vm.StartCompareWithFile(parentBpmnV2Path);
                await WaitUntilAsync(() => vm.IsCompareModeActive && !vm.IsCompareComputing && vm.CompareReport is not null,
                    TimeSpan.FromSeconds(25), "BPMN CompareReady");
                AssertTrue(vm.CompareReport!.Counts.TotalChanges >= 1, "Expected >=1 diff item in BPMN compare");

                foreach (var lens in Enum.GetValues<CompareLens>())
                {
                    vm.CompareLens = lens;
                    await PumpDispatcherAsync(150);
                }
                vm.CompareShowAdded = false;
                vm.CompareShowAdded = true;
                await PumpDispatcherAsync(100);
                vm.ExitCompareMode();
                await PumpDispatcherAsync(100);
                AssertTrue(!vm.IsCompareModeActive, "ExitCompareMode did not exit");

                string pumlNote;
                bool hasRuntime = !string.IsNullOrWhiteSpace(diag.JavaPath) && !string.IsNullOrWhiteSpace(diag.PlantUmlJarPath);
                if (hasRuntime)
                {
                    vm.OpenFile(archPath);
                    await WaitUntilAsync(() => vm.DocumentMode == DiagramDocumentMode.PlantUML, TimeSpan.FromSeconds(10), "Open arch.puml for compare");
                    vm.UpdateCodeFromEditor(archCode.Replace("GET /health", "POST /orders"));
                    vm.CompareActiveWithGitHead();
                    await WaitUntilAsync(() => vm.IsCompareModeActive && !vm.IsCompareComputing && vm.CompareReport is not null,
                        TimeSpan.FromSeconds(25), "PlantUML Git HEAD CompareReady");
                    if (vm.CompareCanToggleUnifiedPlantUml)
                    {
                        vm.SetComparePreferUnifiedPlantUml(false);
                        await PumpDispatcherAsync(200);
                        vm.SetComparePreferUnifiedPlantUml(true);
                        await PumpDispatcherAsync(200);
                    }
                    vm.ExitCompareMode();
                    vm.UpdateCodeFromEditor(archCode);
                    vm.SaveDocument();
                    pumlNote = "PlantUML Git HEAD compare + strategy toggle OK";
                }
                else
                {
                    var merge = PlantUmlDiffEngine.AnalyzeAndMerge(archCode, archCode.Replace("GET /health", "POST /orders"));
                    AssertTrue(merge.Report.Counts.TotalChanges >= 1, "PlantUmlDiffEngine failed");
                    pumlNote = "PlantUML diff engine OK (live compare SKIPPED: missing Java/jar)";
                }

                return $"BPMN Compare ({vm.CompareReport?.Counts.TotalChanges ?? 0} changes) + 4 lenses OK; {pumlNote}";
            });

            // 11. Git Source Control
            await RunSection("11. Git Source Control", async () =>
            {
                vm.ShowGitSidebarTab();
                await PumpDispatcherAsync(80);
                AssertTrue(vm.IsGitRepository, "Expected git repository");

                File.WriteAllText(notesPath, "Updated note for git test\n", Encoding.UTF8);
                vm.RefreshGitStatus();
                await WaitUntilAsync(() => !vm.IsLoadingGit && vm.GitWorkingChangesCount > 0, TimeSpan.FromSeconds(10), "Git change detected");

                var change = vm.EffectiveGitChanges.Single(c => c.RelativePath.Replace('\\', '/') == "notes.txt");
                vm.GitStageFile(change);
                await WaitUntilAsync(() => !vm.IsRunningGitAction && vm.GitSnapshot.Changes.Any(c => c.RelativePath.Replace('\\', '/') == "notes.txt" && c.StagedStatus is not null),
                    TimeSpan.FromSeconds(10), "Git stage notes.txt");

                var staged = vm.GitSnapshot.Changes.Single(c => c.RelativePath.Replace('\\', '/') == "notes.txt");
                vm.GitUnstageFile(staged);
                await WaitUntilAsync(() => !vm.IsRunningGitAction && vm.GitSnapshot.Changes.Any(c => c.RelativePath.Replace('\\', '/') == "notes.txt" && c.StagedStatus is null),
                    TimeSpan.FromSeconds(10), "Git unstage notes.txt");

                var unstaged = vm.GitSnapshot.Changes.Single(c => c.RelativePath.Replace('\\', '/') == "notes.txt");
                vm.GitDiscardFile(unstaged);
                await WaitUntilAsync(() => !vm.IsRunningGitAction && !vm.GitSnapshot.Changes.Any(c => c.RelativePath.Replace('\\', '/') == "notes.txt"),
                    TimeSpan.FromSeconds(10), "Git discard notes.txt");

                File.WriteAllText(Path.Combine(workspaceDir, "git-added.txt"), "hi\n", Encoding.UTF8);
                vm.RefreshGitStatus();
                await WaitUntilAsync(() => !vm.IsLoadingGit && vm.GitSnapshot.Changes.Any(c => c.RelativePath.Replace('\\', '/') == "git-added.txt"),
                    TimeSpan.FromSeconds(10), "Git detect untracked");
                vm.GitStageAll();
                await WaitUntilAsync(() => !vm.IsRunningGitAction && vm.GitSnapshot.Changes.Any(c => c.StagedStatus is not null),
                    TimeSpan.FromSeconds(10), "Git stage all");
                vm.GitCommitMessage = "Self-test commit";
                vm.GitCommit(andPush: false);
                await WaitUntilAsync(() => !vm.IsRunningGitAction && vm.GitSnapshot.RecentCommits.Any(c => c.Subject == "Self-test commit"),
                    TimeSpan.FromSeconds(10), "Git commit");

                var branchRes = GitService.CheckoutBranch("selftest/branch", createNew: true, workspaceDir);
                AssertTrue(branchRes.Succeeded, $"Create branch failed: {branchRes.DisplayMessage}");
                vm.RefreshGitStatus();
                await WaitUntilAsync(() => !vm.IsLoadingGit && vm.GitSnapshot.BranchName == "selftest/branch", TimeSpan.FromSeconds(10), "Branch switch reflected");

                return $"Stage, unstage, discard, stage-all, commit, branch switch ({vm.GitSnapshot.BranchName}) OK";
            });

            // 12. Dialogs & Layout Modes
            await RunSection("12. Dialogs & Layout Modes", async () =>
            {
                vm.OpenFile(archPath);
                await PumpDispatcherAsync(80);

                var tm = new TemplateManagerWindow(vm) { Owner = window };
                tm.Show(); await PumpDispatcherAsync(100); tm.Close();

                var ej = new ExportJpegWindow(vm) { Owner = window };
                ej.Show(); await PumpDispatcherAsync(100); ej.Close();

                var cs = new CompareSnapshotWindow(vm) { Owner = window };
                cs.Show(); await PumpDispatcherAsync(100); cs.Close();

                var tp = new TextPromptDialog("Self-Test", "Prompt check", vm.AppearanceTheme, "demo") { Owner = window };
                tp.Show(); await PumpDispatcherAsync(100); tp.Close();

                vm.ToggleSidebarPane(); await PumpDispatcherAsync(40); vm.ToggleSidebarPane();
                vm.ToggleTextPane(); await PumpDispatcherAsync(40); vm.ToggleTextPane();
                vm.ToggleParamsPane(); await PumpDispatcherAsync(40); vm.ToggleParamsPane();
                vm.ToggleDiagramPlacement(); await PumpDispatcherAsync(60); vm.ToggleDiagramPlacement();
                vm.ToggleDiagramFullScreen(); await PumpDispatcherAsync(60); AssertTrue(vm.IsDiagramFullScreen, "FullScreen failed ON");
                vm.ToggleDiagramFullScreen(); await PumpDispatcherAsync(60); AssertTrue(!vm.IsDiagramFullScreen, "FullScreen failed OFF");
                return "All 4 secondary dialogs + Sidebar/Text/Inspector/Placement/FullScreen toggles OK";
            });

            // 13. SQL DDL / DBML Designer & Whiteboard Format Inspector
            await RunSection("13. SQL DDL/DBML & Whiteboard Inspector", async () =>
            {
                var sqlPath = Path.Combine(workspaceDir, "commerce.sql");
                var dbmlPath = Path.Combine(workspaceDir, "commerce.dbml");
                File.WriteAllText(sqlPath, SqlDdlSupport.StarterEcommerceSqlDdl, Encoding.UTF8);
                File.WriteAllText(dbmlPath, SqlDdlSupport.StarterEcommerceDbml, Encoding.UTF8);

                vm.OpenFile(sqlPath);
                await WaitUntilAsync(() => vm.DocumentMode == DiagramDocumentMode.SqlDdl && !vm.IsRendering && vm.SqlDdlTableCount == 4 && vm.SqlDdlRelationCount == 3 && vm.DiagramPixelWidth > 0,
                    TimeSpan.FromSeconds(25), "SQL DDL WebView2 render");
                AssertTrue(window.SqlDdlPreviewControl.Visibility == Visibility.Visible, "SqlDdlPreview not visible");

                var (svg, sw, sh) = await window.SqlDdlPreviewControl.ExportSvgAsync();
                AssertTrue(svg.Contains("<svg", StringComparison.OrdinalIgnoreCase) && sw > 0 && sh > 0, "SQL DDL ExportSvgAsync invalid");
                var png = await window.SqlDdlPreviewControl.RasterizePngAsync(600, 400, "#FFFFFF");
                AssertTrue(IsPngHeader(png), "SQL DDL RasterizePngAsync did not return PNG");
                var pumlEr = await window.SqlDdlPreviewControl.ExportPlantUmlErAsync();
                AssertTrue(pumlEr.Contains("@startuml", StringComparison.OrdinalIgnoreCase), "ExportPlantUmlErAsync missing @startuml");
                var formattedSql = await window.SqlDdlPreviewControl.ExportFormattedSqlAsync("postgresql");
                AssertTrue(formattedSql.Contains("CREATE TABLE", StringComparison.OrdinalIgnoreCase), "ExportFormattedSqlAsync missing CREATE TABLE");
                var formattedDbml = await window.SqlDdlPreviewControl.ExportFormattedDbmlAsync();
                AssertTrue(formattedDbml.Contains("Table ", StringComparison.OrdinalIgnoreCase), "ExportFormattedDbmlAsync missing Table");

                vm.RunSqlDdlAction("addTable");
                await WaitUntilAsync(() => vm.SqlDdlTableCount >= 5, TimeSpan.FromSeconds(10), "SQL DDL addTable action");
                vm.RunSqlDdlAction("autoLayout");
                await PumpDispatcherAsync(250);

                // Restore clean & open DBML
                vm.UpdateCodeFromEditor(SqlDdlSupport.StarterEcommerceSqlDdl);
                vm.SaveDocument();
                vm.OpenFile(dbmlPath);
                await WaitUntilAsync(() => vm.DocumentMode == DiagramDocumentMode.SqlDdl && vm.SqlDdlSyntax == SqlSchemaSyntax.Dbml && vm.SqlDdlTableCount == 4,
                    TimeSpan.FromSeconds(20), "DBML WebView2 render");

                // Whiteboard v2.0 Format Inspector check
                vm.OpenFile(boardPath);
                await WaitUntilAsync(() => vm.DocumentMode == DiagramDocumentMode.Whiteboard && vm.WhiteboardElementCount > 0,
                    TimeSpan.FromSeconds(15), "Whiteboard v2.0 render");
                vm.RunWhiteboardAction("selectAll");
                await WaitUntilAsync(() => vm.WhiteboardInspectorState.SelectionCount > 0,
                    TimeSpan.FromSeconds(8), "Whiteboard selectionChanged state");
                vm.ApplyWhiteboardStyle(new Dictionary<string, object?> { ["shadow"] = true });
                await PumpDispatcherAsync(200);
                var (wbSvg, wbw, wbh) = await window.WhiteboardPreviewControl.ExportSvgAsync();
                AssertTrue(wbSvg.Contains("<svg", StringComparison.OrdinalIgnoreCase) && wbw > 0 && wbh > 0, "Whiteboard v2.0 SVG export invalid");

                return $"SQL DDL (4->5 tbls, 3 rels), DBML (4 tbls), SVG/PNG/ER/SQL/DBML exports, Whiteboard v2.0 Format Inspector ({vm.WhiteboardInspectorState.SelectionCount} sel) OK";
            });

            // 14. JSON/HTTP Viewer, EF Core Snapshot Extraction & PG Workbench
            await RunSection("14. JSON/HTTP Viewer, EF Core Extractor & PG Workbench", async () =>
            {
                var jsonPath = Path.Combine(workspaceDir, "orders.json");
                var yamlPath = Path.Combine(workspaceDir, "service.yaml");
                var httpPath = Path.Combine(workspaceDir, "api.http");
                var snapPath = Path.Combine(workspaceDir, "SampleDbContextModelSnapshot.cs");

                File.WriteAllText(jsonPath, JsonDataSupport.StarterJson, Encoding.UTF8);
                File.WriteAllText(yamlPath, "service: orders-api\nport: 8080\nfeatures:\n  retries: 3\n", Encoding.UTF8);
                File.WriteAllText(httpPath, JsonDataSupport.StarterHttpRequests, Encoding.UTF8);
                File.WriteAllText(snapPath, """
                    partial class SampleDbContextModelSnapshot : ModelSnapshot
                    {
                        protected override void BuildModel(ModelBuilder modelBuilder)
                        {
                            modelBuilder.HasDefaultSchema("demo");
                            modelBuilder.Entity("Demo.Account", b =>
                            {
                                b.Property<Guid>("Id").HasColumnType("uuid").HasColumnName("id");
                                b.Property<string>("Owner").IsRequired().HasMaxLength(100).HasColumnType("character varying(100)").HasColumnName("owner");
                                b.HasKey("Id").HasName("pk_accounts");
                                b.ToTable("accounts", "demo");
                            });
                        }
                    }
                    """, Encoding.UTF8);

                // JSON viewer live render + minify / format round-trip
                vm.OpenFile(jsonPath);
                await WaitUntilAsync(() => vm.DocumentMode == DiagramDocumentMode.JsonData && !vm.IsRendering && vm.JsonDataNodeCount > 0,
                    TimeSpan.FromSeconds(20), "JSON viewer initial render");
                var origNodes = vm.JsonDataNodeCount;
                vm.RunJsonDataAction("minify");
                await WaitUntilAsync(() => !vm.SourceCode.Trim().Contains('\n'), TimeSpan.FromSeconds(10), "JSON minify action");
                vm.RunJsonDataAction("format");
                await WaitUntilAsync(() => vm.SourceCode.Contains('\n'), TimeSpan.FromSeconds(10), "JSON format action");

                // Restore clean JSON before opening other files
                vm.UpdateCodeFromEditor(JsonDataSupport.StarterJson);
                vm.SaveDocument();

                // YAML & HTTP viewers
                vm.OpenFile(yamlPath);
                await WaitUntilAsync(() => vm.DocumentMode == DiagramDocumentMode.JsonData && vm.JsonDataFlavor == StructuredDataFlavor.Yaml && !vm.IsRendering,
                    TimeSpan.FromSeconds(15), "YAML viewer render");
                AssertTrue(vm.SyntaxError is null, $"Unexpected YAML error: {vm.SyntaxError?.Message}");

                vm.OpenFile(httpPath);
                await WaitUntilAsync(() => vm.DocumentMode == DiagramDocumentMode.JsonData && vm.JsonDataFlavor == StructuredDataFlavor.Http && !vm.IsRendering,
                    TimeSpan.FromSeconds(15), "HTTP viewer render");
                AssertTrue(vm.SyntaxError is null, $"Unexpected HTTP error: {vm.SyntaxError?.Message}");

                // Malformed JSON error detection
                vm.OpenFile(jsonPath);
                await WaitUntilAsync(() => vm.DocumentMode == DiagramDocumentMode.JsonData && !vm.IsRendering, TimeSpan.FromSeconds(10), "Re-open orders.json");
                vm.UpdateCodeFromEditor("{\n  \"broken\": \n}");
                await WaitUntilAsync(() => vm.SyntaxError is not null, TimeSpan.FromSeconds(8), "Malformed JSON syntax error");
                vm.UpdateCodeFromEditor(JsonDataSupport.StarterJson);
                vm.SaveDocument();

                // EF Core snapshot extraction -> SQL DDL -> live WebView2 ER diagram
                vm.ImportEfMigrationsFromPath(snapPath);
                AssertTrue(vm.DocumentMode == DiagramDocumentMode.SqlDdl, "EF import must open SQL DDL mode");
                AssertTrue(vm.SourceCode.Contains("CREATE TABLE IF NOT EXISTS demo.accounts", StringComparison.Ordinal), "Extracted SQL missing demo.accounts");
                await WaitUntilAsync(() => !vm.IsRendering && vm.DiagramPixelWidth > 0, TimeSpan.FromSeconds(20), "Extracted EF SQL ER render");
                var (efSvg, efW, efH) = await window.SqlDdlPreviewControl.ExportSvgAsync();
                AssertTrue(efSvg.Contains("<svg", StringComparison.OrdinalIgnoreCase) && efW > 0 && efH > 0, "EF extracted SQL SVG invalid");

                // SQL Console layout & mock query result formatting
                vm.SqlWorkbenchMode = SqlWorkbenchViewMode.Console;
                var mockRes = new PgQueryResult(
                    Succeeded: true,
                    Columns: ["id", "name", "note"],
                    Rows: [["1", "alpha", PgDockerRunner.NullSentinel]],
                    Notices: ["SELECT 1"],
                    DurationMs: 4,
                    RowCount: 1,
                    Database: "sandbox");
                vm.SetMockPgQueryResultForTest(mockRes);
                await PumpDispatcherAsync(250);
                AssertTrue(window.PgResultsControlPanel.Visibility == Visibility.Visible, "PgResultsControl must be visible in Console mode");
                var csv = vm.FormatPgResultAsCsv(mockRes);
                var jsonOut = vm.FormatPgResultAsJson(mockRes);
                var mdOut = vm.FormatPgResultAsMarkdown(mockRes);
                AssertTrue(csv.Contains("id,name,note", StringComparison.Ordinal), "CSV format mismatch");
                AssertTrue(jsonOut.Contains("\"note\": null", StringComparison.Ordinal), "JSON format NULL mismatch");
                AssertTrue(mdOut.Contains("| NULL |", StringComparison.Ordinal), "Markdown format NULL mismatch");

                // Database Navigator sidebar & graceful Docker status check
                vm.ToggleActivityTab(SidebarTab.Database);
                await PumpDispatcherAsync(200);
                AssertTrue(window.DatabaseNavigatorControl.Visibility == Visibility.Visible, "DatabaseNavigator must be visible when DB tab active");
                await vm.RefreshPgDockerStatusAsync();
                await PumpDispatcherAsync(150);
                AssertTrue(!string.IsNullOrWhiteSpace(vm.PgDockerStatus.Message), "PG Docker status message must be non-empty");

                // Restore defaults cleanly
                vm.SqlWorkbenchMode = SqlWorkbenchViewMode.ErDiagram;
                vm.ToggleActivityTab(SidebarTab.Files);
                await PumpDispatcherAsync(100);

                return $"JSON ({origNodes} nodes, minify/format OK), YAML, HTTP, EF snapshot->ER ({efW}x{efH}), SQL Console formatters, DB Navigator ({vm.PgDockerStatus.Message}) OK";
            });

            // 15. Editor Find/Replace, Workspace Search & Embedded PlantUML in Markdown
            await RunSection("15. Find/Replace, Workspace Search & Embedded PUML", async () =>
            {
                var embedMdPath = Path.Combine(workspaceDir, "embedded-arch.md");
                const string embedMd = """
                    # Embedded Architecture

                    Overview prose before diagram.

                    ```plantuml
                    @startuml
                    Alice -> Bob : Embedded
                    @enduml
                    ```

                    End of Embedded notes.
                    """;
                File.WriteAllText(embedMdPath, embedMd.Replace("\r\n", "\n", StringComparison.Ordinal), Encoding.UTF8);
                vm.RefreshWorkspaceTree(silent: true);

                // Open Markdown & wait for embedded PlantUML SVG to render inside WebView2 DOM
                vm.OpenFile(embedMdPath);
                await WaitUntilAsync(() => vm.DocumentMode == DiagramDocumentMode.Markdown && !vm.IsRendering,
                    TimeSpan.FromSeconds(15), "Markdown embedded doc load");
                var embedSw = Stopwatch.StartNew();
                int embedSvgCount = 0;
                while (embedSw.Elapsed < TimeSpan.FromSeconds(25))
                {
                    embedSvgCount = await window.MarkdownPreviewControl.InspectEmbeddedPlantUmlCountAsync();
                    if (embedSvgCount >= 1) break;
                    await PumpDispatcherAsync(120);
                }
                AssertTrue(embedSvgCount >= 1, $"Expected >=1 embedded PlantUML SVG inside Markdown WebView2, got {embedSvgCount}");

                // Editor Find & Replace
                if (!vm.IsTextVisible) vm.ToggleTextPane();
                await PumpDispatcherAsync(100);
                var ed = window.CodeEditorControlPanel;
                ed.OpenFind(showReplace: true);
                ed.FindQuery = "Embedded";
                await PumpDispatcherAsync(80);
                AssertTrue(ed.FindMatchCount >= 2, $"Expected >=2 Find matches for 'Embedded', got {ed.FindMatchCount}");
                ed.ReplaceText = "InlineDiagram";
                ed.ReplaceCurrent();
                await PumpDispatcherAsync(80);
                AssertTrue(vm.SourceCode.Contains("InlineDiagram", StringComparison.Ordinal), "ReplaceCurrent did not update source");
                ed.ReplaceAll();
                await PumpDispatcherAsync(80);
                AssertTrue(!vm.SourceCode.Contains("Embedded", StringComparison.Ordinal), "ReplaceAll left 'Embedded' behind");
                ed.CloseFind();
                AssertTrue(!ed.IsFindBarOpen, "Find bar did not close");

                // Restore clean Markdown
                vm.UpdateCodeFromEditor(embedMd.Replace("\r\n", "\n", StringComparison.Ordinal));
                vm.SaveDocument();

                // Workspace Search Sidebar (including unsaved buffer)
                vm.ShowWorkspaceSearchSidebar();
                await PumpDispatcherAsync(150);
                AssertTrue(window.WorkspaceSearchSidebarControl.Visibility == Visibility.Visible, "WorkspaceSearchSidebar must be visible");
                vm.UpdateCodeFromEditor(embedMd.Replace("\r\n", "\n", StringComparison.Ordinal) + "\nUnsavedPhase1Marker\n");
                vm.WorkspaceSearchQuery = "UnsavedPhase1Marker";
                await vm.RunWorkspaceSearchNowAsync();
                await PumpDispatcherAsync(100);
                AssertTrue(vm.WorkspaceSearchResult.TotalMatchCount >= 1, "Workspace search must find unsaved buffer marker");

                vm.WorkspaceSearchQuery = "Gateway";
                await vm.RunWorkspaceSearchNowAsync();
                await PumpDispatcherAsync(100);
                AssertTrue(vm.WorkspaceSearchResult.TotalMatchCount >= 1, "Workspace search must find 'Gateway' on disk");
                var firstFile = vm.WorkspaceSearchResult.Files[0];
                var firstMatch = firstFile.Matches[0];
                vm.OpenWorkspaceSearchMatch(firstFile, firstMatch);
                await PumpDispatcherAsync(120);

                // Restore clean state
                vm.OpenFile(embedMdPath);
                vm.UpdateCodeFromEditor(embedMd.Replace("\r\n", "\n", StringComparison.Ordinal));
                vm.SaveDocument();
                vm.ClearWorkspaceSearch();
                vm.ToggleActivityTab(SidebarTab.Files);
                await PumpDispatcherAsync(100);

                return "Embedded PlantUML SVG in Markdown OK, Editor Find/Replace (Replace+ReplaceAll) OK, Workspace Search (disk+unsaved) OK";
            });

            // 16. Recent Workspaces, Multi-Window Session, In-App Manual & Shortcuts
            await RunSection("16. Recents, Multi-Window, Manual & Shortcuts", async () =>
            {
                // Recent workspaces contains our temp workspace (isolated inside temp settings.json)
                AssertTrue(vm.RecentWorkspaces.Any(r =>
                    string.Equals(WorkspaceScanner.CanonicalPath(r.Path), WorkspaceScanner.CanonicalPath(workspaceDir), StringComparison.OrdinalIgnoreCase)),
                    "RecentWorkspaces did not record opened temp workspace");

                // In-app Manual window + live embedded PlantUML chapter render
                var manualWin = new ManualWindow(vm, vm.SharedRenderService, "plantuml") { Owner = window };
                manualWin.Show();
                var manSw = Stopwatch.StartNew();
                int manSvgCount = 0;
                while (manSw.Elapsed < TimeSpan.FromSeconds(25))
                {
                    manSvgCount = await manualWin.PreviewControl.InspectEmbeddedPlantUmlCountAsync();
                    if (manSvgCount >= 1) break;
                    await PumpDispatcherAsync(120);
                }
                AssertTrue(manSvgCount >= 1, $"Expected >=1 embedded PlantUML SVG in Manual 02-plantuml.md, got {manSvgCount}");
                manualWin.Close();
                await PumpDispatcherAsync(120);

                // Shortcuts cheat sheet filter
                var shortcutsWin = new ShortcutsWindow(vm.AppearanceTheme) { Owner = window };
                shortcutsWin.Show();
                await PumpDispatcherAsync(80);
                shortcutsWin.SetFilter("Find");
                await PumpDispatcherAsync(60);
                AssertTrue(shortcutsWin.DisplayedShortcutCount >= 3, $"Expected >=3 shortcuts matching 'Find', got {shortcutsWin.DisplayedShortcutCount}");
                shortcutsWin.Close();
                await PumpDispatcherAsync(80);

                // Multi-window session sharing PlantUmlRenderService
                var secondSettings = Path.Combine(tempRoot, "settings-win2.json");
                var secondVm = new StudioViewModel(secondSettings, templatesPath, vm.SharedRenderService, ownsRenderService: false, restoreLastWorkspace: false);
                var secondWin = new MainWindow(null, secondVm) { SuppressDirtyClosePrompt = true, SuppressModalDialogs = true };
                secondWin.Show();
                await PumpDispatcherAsync(180);
                AssertTrue(secondWin.IsLoaded, "Second MainWindow did not load");
                secondWin.Close();
                await PumpDispatcherAsync(200);

                // Verify shared render service still works after second window closed
                var postCloseRender = await vm.SharedRenderService.RenderSvgAsync("@startuml\nA -> B : Alive\n@enduml");
                AssertTrue(postCloseRender.SyntaxError is null && postCloseRender.SvgString.Contains("<svg", StringComparison.OrdinalIgnoreCase),
                    "Shared PlantUmlRenderService stopped working after closing secondary window");

                return $"Recents ({vm.RecentWorkspaces.Count}), Manual 02-plantuml.md ({manSvgCount} embed SVGs), Shortcuts ({shortcutsWin.DisplayedShortcutCount} 'Find'), Multi-window shared JVM OK";
            });

            // 17. Extended Structured Compare (SQL, OpenAPI, JSON)
            await RunSection("17. Extended Structured Compare (SQL, OpenAPI, JSON)", async () =>
            {
                // 1) SQL/DBML Schema Compare + Migration SQL
                var sqlPath = Path.Combine(workspaceDir, "schema.sql");
                if (!File.Exists(sqlPath))
                {
                    File.WriteAllText(sqlPath, "CREATE TABLE users (id uuid PRIMARY KEY, email varchar(255) NOT NULL, display_name text);\nCREATE TABLE orders (id uuid PRIMARY KEY, user_id uuid REFERENCES users(id));\n", Encoding.UTF8);
                }
                vm.OpenFile(sqlPath);
                await PumpDispatcherAsync(100);
                var baseSql = "CREATE TABLE users (id uuid PRIMARY KEY, email varchar(100) NOT NULL, legacy_col int);\n";
                vm.StartCompareWithPastedSnapshot(baseSql, "Base SQL Snapshot");
                await WaitUntilAsync(() => !vm.IsCompareComputing && vm.CompareReport is not null, TimeSpan.FromSeconds(10), "SQL structured compare");
                await PumpDispatcherAsync(120);
                AssertTrue(vm.CompareReport!.Strategy == CompareStrategy.SqlSchemaDiff, $"Expected SqlSchemaDiff, got {vm.CompareReport.Strategy}");
                AssertTrue(window.StructuredCompareControlPanel.Visibility == Visibility.Visible, "StructuredCompareControl should be visible for SQL diff");
                AssertTrue(window.ComparePreviewControl.Visibility == Visibility.Collapsed, "ComparePreviewControl should be collapsed for SQL diff");
                AssertTrue(window.StructuredCompareControlPanel.DisplayedItemCount >= 1, "Expected >=1 SQL diff card");
                var migSql = vm.CompareGeneratedMigrationSql ?? string.Empty;
                AssertTrue(migSql.Contains("ALTER TABLE", StringComparison.OrdinalIgnoreCase) || migSql.Contains("CREATE TABLE", StringComparison.OrdinalIgnoreCase),
                    "Generated migration SQL missing ALTER/CREATE statements");
                vm.OpenCompareMigrationSql();
                await PumpDispatcherAsync(100);
                AssertTrue(vm.DocumentMode == DiagramDocumentMode.SqlDdl && !vm.IsCompareModeActive, "OpenCompareMigrationSql should exit compare and open SQL buffer");
                AssertTrue(vm.SourceCode.Contains("Topograph SQL Schema Diff", StringComparison.Ordinal), "Migration SQL buffer content mismatch");

                // 2) OpenAPI Contract Compare + Breaking Only toggle
                var apiPath = Path.Combine(workspaceDir, "compare-api.yaml");
                const string apiTarget = """
                    openapi: 3.0.3
                    info:
                      title: Compare API
                      version: 2.0.0
                    paths:
                      /items:
                        get:
                          responses:
                            '200':
                              description: OK
                        post:
                          responses:
                            '201':
                              description: Created
                    """;
                const string apiBase = """
                    openapi: 3.0.3
                    info:
                      title: Compare API
                      version: 1.0.0
                    paths:
                      /items:
                        get:
                          responses:
                            '200':
                              description: OK
                        delete:
                          responses:
                            '204':
                              description: Deleted
                    """;
                File.WriteAllText(apiPath, apiTarget, Encoding.UTF8);
                vm.OpenFile(apiPath);
                await PumpDispatcherAsync(100);
                vm.StartCompareWithPastedSnapshot(apiBase, "OpenAPI v1");
                await WaitUntilAsync(() => !vm.IsCompareComputing && vm.CompareReport is not null, TimeSpan.FromSeconds(10), "OpenAPI structured compare");
                await PumpDispatcherAsync(120);
                AssertTrue(vm.CompareReport!.Strategy == CompareStrategy.OpenApiDiff, $"Expected OpenApiDiff, got {vm.CompareReport.Strategy}");
                int totalApiItems = window.StructuredCompareControlPanel.DisplayedItemCount;
                AssertTrue(totalApiItems >= 2, $"Expected >=2 OpenAPI diff items (DELETE removed + POST added), got {totalApiItems}");
                window.StructuredCompareControlPanel.BreakingOnlyFilter = true;
                await PumpDispatcherAsync(60);
                int breakingOnlyItems = window.StructuredCompareControlPanel.DisplayedItemCount;
                AssertTrue(breakingOnlyItems >= 1 && breakingOnlyItems < totalApiItems,
                    $"BreakingOnly filter did not narrow OpenAPI items ({breakingOnlyItems}/{totalApiItems})");
                window.StructuredCompareControlPanel.BreakingOnlyFilter = false;
                vm.ExitCompareMode();
                await PumpDispatcherAsync(80);

                // 3) JSON Data Compare + Search filter
                var jsonPath = Path.Combine(workspaceDir, "config.json");
                File.WriteAllText(jsonPath, "{\n  \"service\": \"topograph\",\n  \"retries\": 5,\n  \"timeoutMs\": 2000\n}\n", Encoding.UTF8);
                vm.OpenFile(jsonPath);
                await PumpDispatcherAsync(100);
                vm.StartCompareWithPastedSnapshot("{\n  \"service\": \"topograph\",\n  \"retries\": 2\n}\n", "Config Base");
                await WaitUntilAsync(() => !vm.IsCompareComputing && vm.CompareReport is not null, TimeSpan.FromSeconds(10), "JSON structured compare");
                await PumpDispatcherAsync(120);
                AssertTrue(vm.CompareReport!.Strategy == CompareStrategy.JsonDataDiff, $"Expected JsonDataDiff, got {vm.CompareReport.Strategy}");
                int jsonItems = window.StructuredCompareControlPanel.DisplayedItemCount;
                AssertTrue(jsonItems >= 2, $"Expected >=2 JSON diff items, got {jsonItems}");
                window.StructuredCompareControlPanel.SearchFilter = "timeoutMs";
                await PumpDispatcherAsync(60);
                AssertTrue(window.StructuredCompareControlPanel.DisplayedItemCount == 1, $"Expected 1 JSON item matching 'timeoutMs', got {window.StructuredCompareControlPanel.DisplayedItemCount}");
                window.StructuredCompareControlPanel.SearchFilter = string.Empty;
                vm.ExitCompareMode();
                await PumpDispatcherAsync(80);

                return $"SQL diff + Migration SQL OK, OpenAPI diff ({breakingOnlyItems}/{totalApiItems} breaking) OK, JSON diff ({jsonItems} items) + search OK";
            });

            // 18. Markdown Formatting Toolbar, Command Palette & Workspace Linting
            await RunSection("18. Markdown Toolbar, Command Palette & Lint", async () =>
            {
                var mdFmtPath = Path.Combine(workspaceDir, "fmt-test.md");
                File.WriteAllText(mdFmtPath, "# Guide\n\nIntro line\n", Encoding.UTF8);
                vm.OpenFile(mdFmtPath);
                await PumpDispatcherAsync(100);
                AssertTrue(vm.DocumentMode == DiagramDocumentMode.Markdown, "Expected Markdown mode for fmt-test.md");

                vm.ApplyMarkdownFormat(MarkdownFormatAction.Bold);
                await PumpDispatcherAsync(100);
                AssertTrue(vm.SourceCode.Contains("**bold text**", StringComparison.Ordinal), "Bold formatting did not insert markers");

                vm.ApplyMarkdownFormat(MarkdownFormatAction.Bold);
                await PumpDispatcherAsync(100);
                AssertTrue(!vm.SourceCode.Contains("**", StringComparison.Ordinal), "Second Bold trigger should unwrap markers");

                vm.ApplyMarkdownFormat(MarkdownFormatAction.PlantUmlBlock);
                await PumpDispatcherAsync(100);
                AssertTrue(MarkdownPlantUmlSupport.ExtractBlocks(vm.SourceCode).Count >= 1, "PlantUML block trigger failed");

                // Command Palette filter check
                var palette = new CommandPaletteWindow(vm) { Owner = window };
                palette.Show();
                await PumpDispatcherAsync(80);
                palette.SetQuery("Lint");
                await PumpDispatcherAsync(60);
                AssertTrue(palette.DisplayedCommandCount >= 2, $"Expected >=2 Command Palette items for 'Lint', got {palette.DisplayedCommandCount}");
                int lintCmds = palette.DisplayedCommandCount;
                palette.Close();
                await PumpDispatcherAsync(60);

                // Workspace Lint + Diagnostics window
                var brokenPuml = Path.Combine(workspaceDir, "lint-broken.puml");
                File.WriteAllText(brokenPuml, "@startuml\n!include nonexistent-file.puml\nA -> B\n@enduml\n", Encoding.UTF8);
                vm.RefreshWorkspaceTree(silent: true);
                await WaitUntilAsync(() => !vm.IsLintingWorkspace && vm.WorkspaceLintReport is not null, TimeSpan.FromSeconds(10), "Workspace lint completed");
                AssertTrue(vm.WorkspaceLintReport!.ErrorCount >= 1, "Expected >=1 lint error for broken !include");
                var lintWin = new LintDiagnosticsWindow(vm) { Owner = window };
                lintWin.Show();
                await PumpDispatcherAsync(80);
                lintWin.SetFilter("nonexistent-file", WorkspaceLintSeverity.Error);
                await PumpDispatcherAsync(60);
                AssertTrue(lintWin.DisplayedIssueCount >= 1, "LintDiagnosticsWindow failed to display broken !include error");
                lintWin.Close();
                await PumpDispatcherAsync(60);

                // Clean up test files
                try { File.Delete(brokenPuml); } catch { }
                vm.SaveDocument();
                return $"MD bold wrap/unwrap + PlantUML block OK, CommandPalette ({lintCmds} 'Lint'), LintDiagnostics ({vm.WorkspaceLintReport.ErrorCount} err) OK";
            });

            // 19. Editor Ergonomics, Markdown Outline Inspector & PDF/HTML Export
            await RunSection("19. Editor Ergonomics, MD Outline & PDF/HTML Export", async () =>
            {
                // 1) Format-aware CompareSnapshotWindow in SQL mode
                var sqlSnapPath = Path.Combine(workspaceDir, "schema.sql");
                if (!File.Exists(sqlSnapPath))
                    File.WriteAllText(sqlSnapPath, "CREATE TABLE t (id int PRIMARY KEY);\n", Encoding.UTF8);
                vm.OpenFile(sqlSnapPath);
                await PumpDispatcherAsync(80);
                var snapWin = new CompareSnapshotWindow(vm) { Owner = window };
                snapWin.Show();
                await PumpDispatcherAsync(60);
                snapWin.SetSourceForTest("CREATE TABLE t (id int PRIMARY KEY, note text);");
                await PumpDispatcherAsync(40);
                AssertTrue(snapWin.CanStartForTest, "CompareSnapshotWindow must allow pasting SQL in SqlDdl mode");
                snapWin.Close();
                await PumpDispatcherAsync(60);

                // 2) Markdown Outline Inspector + Embedded PlantUML + Smart Editor Utilities
                var outMdPath = Path.Combine(workspaceDir, "outline-export.md");
                const string outMd = "# Overview\n\nSome architecture notes.\n\n## Details\n\n```plantuml\n@startuml\nA -> B : Export\n@enduml\n```\n";
                File.WriteAllText(outMdPath, outMd, Encoding.UTF8);
                vm.OpenFile(outMdPath);
                await PumpDispatcherAsync(180);
                var outlineCtrl = window.InspectorPanel.MarkdownOutlineInspectorPanel;
                AssertTrue(outlineCtrl.Visibility == Visibility.Visible, "MarkdownOutlineInspector should be visible for Markdown files");
                AssertTrue(outlineCtrl.HeadingCount >= 2, $"Expected >=2 headings in outline, got {outlineCtrl.HeadingCount}");
                AssertTrue(outlineCtrl.DiagramBlockCount >= 1, $"Expected >=1 embedded diagram in outline, got {outlineCtrl.DiagramBlockCount}");

                // Wait for Markdown WebView2 to finish rendering before HTML/PDF export
                var mdExpSw = Stopwatch.StartNew();
                int mdSvgCount = 0;
                while (mdExpSw.Elapsed < TimeSpan.FromSeconds(20))
                {
                    mdSvgCount = await window.MarkdownPreviewControl.InspectEmbeddedPlantUmlCountAsync();
                    if (mdSvgCount >= 1) break;
                    await PumpDispatcherAsync(150);
                }

                // 3) Standalone HTML Export
                var html = await window.MarkdownPreviewControl.BuildStandaloneHtmlAsync("Overview Export");
                AssertTrue(html.Contains("<!DOCTYPE html>", StringComparison.OrdinalIgnoreCase), "Exported HTML missing DOCTYPE");
                AssertTrue(html.Contains("Overview", StringComparison.Ordinal), "Exported HTML missing document heading");

                // 4) PDF Export via CoreWebView2.PrintToPdfAsync
                var tempPdf = Path.Combine(tempRoot, "outline-export.pdf");
                bool pdfOk = await window.MarkdownPreviewControl.ExportPdfAsync(tempPdf);
                AssertTrue(pdfOk && File.Exists(tempPdf), "ExportPdfAsync did not produce PDF file");
                var pdfHeader = File.ReadAllBytes(tempPdf);
                AssertTrue(pdfHeader.Length > 100 && Encoding.ASCII.GetString(pdfHeader, 0, 5) == "%PDF-", "Exported PDF missing %PDF- header");

                // 5) Live Editor Ergonomics (DuplicateLine, ToggleComment, MoveDown, MoveUp, Indent, Dedent) & Ctrl+D unbinding
                AssertTrue(!window.CodeEditorPanel.HasBuiltInCtrlDDeleteLineBinding(),
                    "AvalonEdit built-in Ctrl+D DeleteLine binding must be removed");
                window.CodeEditorPanel.ApplyEditorUtility(EditorTextUtilityAction.DuplicateLine);
                await PumpDispatcherAsync(50);
                window.CodeEditorPanel.ApplyEditorUtility(EditorTextUtilityAction.ToggleComment);
                await PumpDispatcherAsync(50);
                window.CodeEditorPanel.ApplyEditorUtility(EditorTextUtilityAction.MoveLineDown);
                await PumpDispatcherAsync(50);
                window.CodeEditorPanel.ApplyEditorUtility(EditorTextUtilityAction.MoveLineUp);
                await PumpDispatcherAsync(50);
                window.CodeEditorPanel.ApplyEditorUtility(EditorTextUtilityAction.Indent);
                await PumpDispatcherAsync(50);
                window.CodeEditorPanel.ApplyEditorUtility(EditorTextUtilityAction.Dedent);
                await PumpDispatcherAsync(50);

                // 6) Close active tab cleanly
                int beforeTabs = vm.OpenEditorsList.Count;
                vm.CloseActiveTab();
                await PumpDispatcherAsync(80);
                AssertTrue(vm.OpenEditorsList.Count < beforeTabs || !vm.HasActiveDocument, "CloseActiveTab did not close active tab");

                return $"CompareSnapshot SQL OK, MD Outline ({outlineCtrl.HeadingCount}h/{outlineCtrl.DiagramBlockCount}d), HTML ({html.Length}B) + PDF ({pdfHeader.Length}B) OK, Editor utilities & Ctrl+W CloseTab OK";
            });

            // 20. Mermaid 11, Frontmatter + Embedded Mermaid, Workbench Topology, Impact Map, OpenAPI->PUML & Compare Report
            await RunSection("20. Mermaid 11, Workbench, Impact Map & Bridge", async () =>
            {
                // 1) Offline Mermaid 11 WebView2 render + SVG/PNG export
                vm.CreateBlankMermaidDiagram();
                await PumpDispatcherAsync(150);
                var mmdSw = Stopwatch.StartNew();
                while (mmdSw.Elapsed < TimeSpan.FromSeconds(25))
                {
                    if (!vm.IsRendering && vm.DiagramPixelWidth > 20 && vm.DiagramPixelHeight > 20) break;
                    await PumpDispatcherAsync(150);
                }
                AssertTrue(vm.DocumentMode == DiagramDocumentMode.Mermaid && vm.DiagramPixelWidth > 20,
                    $"Mermaid WebView2 render failed (w={vm.DiagramPixelWidth}, h={vm.DiagramPixelHeight}, err='{vm.SyntaxError?.Message}')");
                var mmdSvg = await window.MermaidPreviewControl.ExportSvgAsync();
                AssertTrue(mmdSvg.Contains("<svg", StringComparison.OrdinalIgnoreCase), "Mermaid SVG export missing <svg");
                var mmdPng = await window.MermaidPreviewControl.ExportPngBytesAsync(1.5);
                AssertTrue(mmdPng.Length > 100 && mmdPng[0] == 0x89, "Mermaid PNG export invalid");

                var prevMmdRev = vm.WebPreviewRevision;
                vm.UpdateCodeFromEditor(MermaidSupport.BlankFlowchart + "\n  D --> E[Cache]");
                var mmdEditSw = Stopwatch.StartNew();
                while (mmdEditSw.Elapsed < TimeSpan.FromSeconds(10))
                {
                    if (vm.WebPreviewRevision > prevMmdRev && !vm.IsRendering) break;
                    await PumpDispatcherAsync(100);
                }
                AssertTrue(vm.WebPreviewRevision > prevMmdRev && !vm.IsRendering && vm.SyntaxError is null,
                    $"Mermaid live editor refresh failed (rev {prevMmdRev}->{vm.WebPreviewRevision}, err='{vm.SyntaxError?.Message}')");

                // 2) Markdown YAML Frontmatter bar + embedded Mermaid SVG
                var mdFmPath = Path.Combine(tempRoot, "frontmatter-mermaid.md");
                File.WriteAllText(mdFmPath, """
                    ---
                    title: "Architecture Spec"
                    owner: Platform
                    ---
                    # Architecture Spec

                    ```mermaid
                    flowchart LR
                      Client --> API --> DB
                    ```
                    """);
                vm.OpenFile(mdFmPath, asPreview: false);
                await PumpDispatcherAsync(250);
                bool hasFm = false;
                int mdMmdCount = 0;
                var fmSw = Stopwatch.StartNew();
                while (fmSw.Elapsed < TimeSpan.FromSeconds(25))
                {
                    hasFm = await window.MarkdownPreviewControl.HasFrontmatterBarAsync();
                    mdMmdCount = await window.MarkdownPreviewControl.InspectEmbeddedMermaidCountAsync();
                    if (hasFm && mdMmdCount >= 1) break;
                    await PumpDispatcherAsync(150);
                }
                AssertTrue(hasFm, "Markdown YAML frontmatter bar did not render");
                AssertTrue(mdMmdCount >= 1, $"Expected >=1 embedded Mermaid SVG in Markdown, got {mdMmdCount}");

                // 3) Pinned files, scope filter & Sandbox baseline compare + Compare Report export
                var modDir = Path.Combine(workspaceDir, "payments");
                var sbDir = Path.Combine(modDir, "sandbox");
                Directory.CreateDirectory(sbDir);
                var basePuml = Path.Combine(modDir, "flow.puml");
                var sbPuml = Path.Combine(sbDir, "flow.puml");
                File.WriteAllText(basePuml, "@startuml\nA -> B : v1\n@enduml");
                File.WriteAllText(sbPuml, "@startuml\nA -> B : v2\nB -> C : audit\n@enduml");
                vm.RefreshWorkspaceTree(silent: true);
                vm.TogglePinned(sbPuml);
                AssertTrue(vm.IsPinned(sbPuml), "Expected sandbox file to be pinned");
                vm.ExplorerScopeFilter = WorkspaceScopeFilter.Sandbox;
                await PumpDispatcherAsync(60);
                vm.ExplorerScopeFilter = WorkspaceScopeFilter.All;
                vm.TogglePinned(sbPuml);

                vm.OpenFile(sbPuml, asPreview: false);
                AssertTrue(vm.CanPromoteToModule(sbPuml), "Sandbox file should be promotable");
                AssertTrue(vm.CanCompareActiveWithModuleBaseline, "Sandbox file should detect module baseline");
                vm.CompareWithModuleBaseline(sbPuml);
                var cmpSw = Stopwatch.StartNew();
                while (cmpSw.Elapsed < TimeSpan.FromSeconds(15))
                {
                    if (!vm.IsCompareComputing && vm.CompareReport is not null) break;
                    await PumpDispatcherAsync(100);
                }
                var mdRepPath = Path.Combine(tempRoot, "compare-out.md");
                var htmlRepPath = Path.Combine(tempRoot, "compare-out.html");
                vm.ExportCompareReport(mdRepPath, asHtml: false);
                vm.ExportCompareReport(htmlRepPath, asHtml: true);
                AssertTrue(File.Exists(mdRepPath) && File.ReadAllText(mdRepPath).Contains("# Compare Report"), "Compare MD report export failed");
                AssertTrue(File.Exists(htmlRepPath) && File.ReadAllText(htmlRepPath).Contains("<!DOCTYPE html>"), "Compare HTML report export failed");
                vm.ExitCompareMode();

                // 4) OpenAPI -> PlantUML Overview conversion
                var apiPath = Path.Combine(tempRoot, "mini-openapi.json");
                File.WriteAllText(apiPath, """{"openapi":"3.0.3","info":{"title":"Mini","version":"1.0"},"paths":{"/ping":{"get":{"tags":["Health"],"summary":"Ping"}}}}""");
                vm.OpenFile(apiPath, asPreview: false);
                await PumpDispatcherAsync(80);
                vm.ConvertActiveOpenApiToPlantUml();
                await PumpDispatcherAsync(80);
                AssertTrue(vm.DocumentMode == DiagramDocumentMode.PlantUML && vm.SourceCode.Contains("GET /ping : Ping"),
                    "OpenAPI to PlantUML conversion failed");

                // 5) Workspace Impact Map graph + window lifecycle
                await vm.RefreshImpactMapAsync();
                AssertTrue(vm.ImpactGraphJson.Contains("sandboxOverride", StringComparison.Ordinal),
                    "Impact map missing sandboxOverride edge");
                var impactWin = new WorkspaceImpactMapWindow(vm) { Owner = window };
                impactWin.Show();
                await PumpDispatcherAsync(250);
                impactWin.Close();
                await PumpDispatcherAsync(100);

                return $"Mermaid ({vm.DiagramPixelWidth}px/SVG {mmdSvg.Length}B/PNG {mmdPng.Length}B), MD FM+MMD OK, Pin/Scope/Baseline/Reports OK, OpenAPI->PUML OK, ImpactMap OK";
            });
        }
        finally
        {
            if (window is not null)
            {
                try
                {
                    LogLive("Closing MainWindow...");
                    window.SuppressDirtyClosePrompt = true;
                    window.Close();
                    await PumpDispatcherAsync(250);
                    LogLive("MainWindow closed.");
                }
                catch (Exception ex) { LogLive($"Close err: {ex.Message}"); }
            }
            if (vm is not null)
            {
                try
                {
                    LogLive("Disposing ViewModel...");
                    await vm.DisposeAsync();
                    LogLive("ViewModel disposed.");
                }
                catch (Exception ex) { LogLive($"Dispose err: {ex.Message}"); }
            }
            try { Directory.Delete(tempRoot, recursive: true); } catch { }
        }

        List<string> errorsCopy;
        lock (unhandledErrors) errorsCopy = [.. unhandledErrors];
        if (errorsCopy.Count > 0)
        {
            Fail("Unhandled Exceptions", string.Join(" | ", errorsCopy));
        }
        else
        {
            Pass("Unhandled Exceptions", "0 unhandled exceptions");
        }

        int passed = results.Count(r => r.Passed);
        int failed = results.Count(r => !r.Passed);
        var sb = new StringBuilder();
        sb.AppendLine($"Topograph Windows UI Self-Test Report ({DateTimeOffset.Now:O})");
        sb.AppendLine($"Duration: {started.Elapsed.TotalSeconds:F1}s | Passed: {passed} | Failed: {failed}");
        sb.AppendLine(new string('-', 78));
        foreach (var r in results)
        {
            sb.AppendLine($"[{(r.Passed ? "PASS" : "FAIL")}] {r.Name}: {r.Detail}");
        }

        var reportText = sb.ToString();
        Console.WriteLine(reportText);
        if (!string.IsNullOrWhiteSpace(reportPath))
        {
            var rdir = Path.GetDirectoryName(Path.GetFullPath(reportPath));
            if (!string.IsNullOrEmpty(rdir)) Directory.CreateDirectory(rdir);
            File.WriteAllText(reportPath, reportText, Encoding.UTF8);
        }

        return failed == 0 ? 0 : 1;
    }

    private static void AssertTrue(bool cond, string message)
    {
        if (!cond) throw new InvalidOperationException(message);
    }

    private static async Task WaitUntilAsync(Func<bool> predicate, TimeSpan timeout, string what)
    {
        var sw = Stopwatch.StartNew();
        while (sw.Elapsed < timeout)
        {
            if (predicate()) return;
            await PumpDispatcherAsync(80);
        }
        throw new TimeoutException($"Timed out after {timeout.TotalSeconds:F1}s waiting for: {what}");
    }

    private static async Task PumpDispatcherAsync(int delayMs)
    {
        await Application.Current.Dispatcher.InvokeAsync(() => { }, DispatcherPriority.Background);
        await Task.Delay(delayMs);
        await Application.Current.Dispatcher.InvokeAsync(() => { }, DispatcherPriority.Background);
    }

    private static string BrushColor(object? resource) =>
        resource is SolidColorBrush b ? b.Color.ToString() : (resource?.ToString() ?? "null");

    private static bool IsPngHeader(byte[] bytes) =>
        bytes.Length > 24 && bytes[0] == 0x89 && bytes[1] == 0x50 && bytes[2] == 0x4E && bytes[3] == 0x47;

    private static void RunGit(string cwd, params string[] args)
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
        using var p = Process.Start(psi) ?? throw new InvalidOperationException("Failed to start git");
        var err = p.StandardError.ReadToEnd();
        p.WaitForExit();
        if (p.ExitCode != 0) throw new InvalidOperationException($"git {string.Join(' ', args)} failed ({p.ExitCode}): {err}");
    }
}
