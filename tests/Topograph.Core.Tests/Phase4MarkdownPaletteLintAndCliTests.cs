using Topograph.Core;
using Xunit;

namespace Topograph.Core.Tests;

public class Phase4MarkdownPaletteLintAndCliTests
{
    [Fact]
    public void MarkdownFormatter_HandlesInlineHeadingsListsLinksAndCrlf()
    {
        var r1 = MarkdownFormatter.ComputeEdit(MarkdownFormatAction.Bold, "", 0, 0);
        Assert.Equal("**bold text**", r1.ReplacementText);
        Assert.Equal("bold text", r1.ReplacementText.Substring(r1.NewSelectionStart, r1.NewSelectionLength));

        var r2 = MarkdownFormatter.ComputeEdit(MarkdownFormatAction.Bold, "Hello world", 6, 5);
        Assert.Equal("**world**", r2.ReplacementText);

        var bolded = "Hello **world**!";
        var r3 = MarkdownFormatter.ComputeEdit(MarkdownFormatAction.Bold, bolded, 8, 5);
        Assert.Equal(6, r3.ReplacementStart);
        Assert.Equal(9, r3.ReplacementLength);
        Assert.Equal("world", r3.ReplacementText);

        var r3b = MarkdownFormatter.ComputeEdit(MarkdownFormatAction.Bold, bolded, 6, 9);
        Assert.Equal("world", r3b.ReplacementText);

        var rItalic = MarkdownFormatter.ComputeEdit(MarkdownFormatAction.Italic, bolded, 8, 5);
        Assert.Equal("*world*", rItalic.ReplacementText);

        var h2 = MarkdownFormatter.ComputeEdit(MarkdownFormatAction.Heading2, "# Overview", 3, 0);
        Assert.Equal("## Overview", h2.ReplacementText);
        var h2Off = MarkdownFormatter.ComputeEdit(MarkdownFormatAction.Heading2, "## Overview", 3, 0);
        Assert.Equal("Overview", h2Off.ReplacementText);

        const string lines = "alpha\nbeta";
        var bOn = MarkdownFormatter.ComputeEdit(MarkdownFormatAction.BulletList, lines, 0, lines.Length);
        Assert.Equal("- alpha\n- beta", bOn.ReplacementText);
        var bOff = MarkdownFormatter.ComputeEdit(MarkdownFormatAction.BulletList, bOn.ReplacementText, 0, bOn.ReplacementText.Length);
        Assert.Equal("alpha\nbeta", bOff.ReplacementText);

        var nOn = MarkdownFormatter.ComputeEdit(MarkdownFormatAction.NumberedList, lines, 0, lines.Length);
        Assert.Equal("1. alpha\n2. beta", nOn.ReplacementText);
        var nOff = MarkdownFormatter.ComputeEdit(MarkdownFormatAction.NumberedList, nOn.ReplacementText, 0, nOn.ReplacementText.Length);
        Assert.Equal("alpha\nbeta", nOff.ReplacementText);

        var tOn = MarkdownFormatter.ComputeEdit(MarkdownFormatAction.TaskList, lines, 0, lines.Length);
        Assert.Equal("- [ ] alpha\n- [ ] beta", tOn.ReplacementText);

        var urlLink = MarkdownFormatter.ComputeEdit(MarkdownFormatAction.Link, "https://example.com", 0, 19);
        Assert.Equal("[link text](https://example.com)", urlLink.ReplacementText);

        var textLink = MarkdownFormatter.ComputeEdit(MarkdownFormatAction.Link, "Docs", 0, 4);
        Assert.Equal("[Docs](https://)", textLink.ReplacementText);

        var pumlBlock = MarkdownFormatter.ComputeEdit(MarkdownFormatAction.PlantUmlBlock, "Intro", 5, 0);
        Assert.StartsWith("\n```plantuml\n@startuml\n", pumlBlock.ReplacementText, StringComparison.Ordinal);
        Assert.Single(MarkdownPlantUmlSupport.ExtractBlocks("Intro" + pumlBlock.ReplacementText));

        var table = MarkdownFormatter.ComputeEdit(MarkdownFormatAction.Table, "", 0, 0);
        Assert.Contains("| Column 1 | Column 2 | Column 3 |", table.ReplacementText, StringComparison.Ordinal);

        // CRLF preservation
        var crlfH2 = MarkdownFormatter.ComputeEdit(MarkdownFormatAction.Heading2, "# Title\r\nBody\r\n", 2, 0);
        Assert.Equal("## Title\r\n", crlfH2.ReplacementText);

        // Out-of-bounds clamping
        var clamped = MarkdownFormatter.ComputeEdit(MarkdownFormatAction.Bold, "hi", 99, 50);
        Assert.Equal("**bold text**", clamped.ReplacementText);
    }

    [Fact]
    public async Task WorkspaceLintEngine_AndCliDirectoryValidation()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"TopographLintTest-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        var cleanDir = Path.Combine(Path.GetTempPath(), $"TopographLintClean-{Guid.NewGuid():N}");
        Directory.CreateDirectory(cleanDir);
        try
        {
            File.WriteAllText(Path.Combine(tempDir, ".topograph.json"), """
                {
                  "plantUMLRequiredFont": "Inter",
                  "plantUMLRequireTitle": true,
                  "plantUMLDisallowHandwritten": true
                }
                """);

            var pumlPath = Path.Combine(tempDir, "arch.puml");
            File.WriteAllText(pumlPath, """
                @startuml
                !include missing-lib.puml
                !include <C4/C4_Context>
                skinparam handwritten true
                Alice -> Bob : Hi
                @enduml
                """);

            var bpmnPath = Path.Combine(tempDir, "flow.bpmn");
            File.WriteAllText(bpmnPath, """
                <?xml version="1.0" encoding="UTF-8"?>
                <bpmn:definitions xmlns:bpmn="http://www.omg.org/spec/BPMN/20100524/MODEL" id="Def_1">
                  <bpmn:process id="MainProcess" isExecutable="true">
                    <bpmn:callActivity id="Call_1" calledElement="MissingSubProcess" />
                    <bpmn:callActivity id="Call_Dyn" calledElement="${dynamicProc}" />
                  </bpmn:process>
                </bpmn:definitions>
                """);

            var sqlPath = Path.Combine(tempDir, "schema.sql");
            File.WriteAllText(sqlPath, """
                CREATE TABLE parents (id int PRIMARY KEY);
                CREATE TABLE children (
                  parent_id int NOT NULL,
                  FOREIGN KEY (parent_id) REFERENCES parents (id)
                );
                """);

            var apiPath = Path.Combine(tempDir, "openapi.json");
            File.WriteAllText(apiPath, """
                {
                  "openapi": "3.0.3",
                  "info": { "title": "Demo", "version": "1.0" },
                  "paths": {
                    "/items": {
                      "get": {
                        "responses": {
                          "200": {
                            "description": "OK",
                            "content": {
                              "application/json": {
                                "schema": { "$ref": "#/components/schemas/Ghost" }
                              }
                            }
                          }
                        }
                      }
                    }
                  },
                  "components": { "schemas": { "Item": { "type": "object" } } }
                }
                """);

            var report = WorkspaceLintEngine.LintWorkspace(tempDir, [pumlPath, bpmnPath, sqlPath, apiPath]);
            Assert.Equal(4, report.ScannedFileCount);
            Assert.Contains(report.Issues, i => i.RuleId == "puml-broken-include" && i.Severity == WorkspaceLintSeverity.Error);
            Assert.DoesNotContain(report.Issues, i => i.Message.Contains("C4_Context", StringComparison.Ordinal));
            Assert.Contains(report.Issues, i => i.RuleId == "puml-design-code" && i.Message.Contains("Inter", StringComparison.Ordinal));
            Assert.Contains(report.Issues, i => i.RuleId == "puml-design-code" && i.Message.Contains("title", StringComparison.Ordinal));
            Assert.Contains(report.Issues, i => i.RuleId == "puml-design-code" && i.Message.Contains("Handwritten", StringComparison.Ordinal));
            Assert.Contains(report.Issues, i => i.RuleId == "bpmn-unresolved-call-activity" && i.Message.Contains("MissingSubProcess", StringComparison.Ordinal));
            Assert.DoesNotContain(report.Issues, i => i.Message.Contains("${dynamicProc}", StringComparison.Ordinal));
            Assert.Contains(report.Issues, i => i.RuleId == "sql-missing-pk" && i.Message.Contains("children", StringComparison.Ordinal));
            Assert.Contains(report.Issues, i => i.RuleId == "sql-unindexed-fk" && i.Message.Contains("parent_id", StringComparison.Ordinal));
            Assert.Contains(report.Issues, i => i.RuleId == "openapi-broken-ref" && i.Message.Contains("Ghost", StringComparison.Ordinal));

            // JSON pointer unescaping (~1 -> /, ~0 -> ~)
            var doc = new Dictionary<string, object?>
            {
                ["components"] = new Dictionary<string, object?>
                {
                    ["schemas"] = new Dictionary<string, object?>
                    {
                        ["a/b~c"] = new Dictionary<string, object?> { ["type"] = "string" }
                    }
                }
            };
            Assert.True(WorkspaceLintEngine.ResolveJsonPointer("#/components/schemas/a~1b~0c", doc));
            Assert.False(WorkspaceLintEngine.ResolveJsonPointer("#/components/schemas/missing", doc));

            // CLI directory validate returns exit code 2 when errors exist
            int failExit = await TopographCli.RunAsync(["validate", tempDir, "--json"]);
            Assert.Equal(2, failExit);

            // Clean directory returns 0 even with --strict
            File.WriteAllText(Path.Combine(cleanDir, "ok.sql"), "CREATE TABLE ok (id int PRIMARY KEY);");
            int okExit = await TopographCli.RunAsync(["validate", cleanDir, "--strict", "--json"]);
            Assert.Equal(0, okExit);
        }
        finally
        {
            try { Directory.Delete(tempDir, recursive: true); } catch { }
            try { Directory.Delete(cleanDir, recursive: true); } catch { }
        }
    }
}
