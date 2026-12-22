using Topograph.Core;
using Xunit;

namespace Topograph.Core.Tests;

public class Phase5ErgonomicsOutlineAndExportTests
{
    [Fact]
    public void EditorTextUtilities_IndentDedentCommentDuplicateMoveAndSmartNewline()
    {
        const string lines = "line1\nline2";
        var ind = EditorTextUtilities.IndentSelection(lines, 0, lines.Length);
        Assert.Equal("  line1\n  line2", ind.ReplacementText);
        var ded = EditorTextUtilities.DedentSelection(ind.ReplacementText, 0, ind.ReplacementText.Length);
        Assert.Equal("line1\nline2", ded.ReplacementText);

        var pumlComment = EditorTextUtilities.ToggleLineComment("A -> B", 0, 0, DiagramDocumentMode.PlantUML);
        Assert.Equal("' A -> B", pumlComment.ReplacementText);
        var pumlUn = EditorTextUtilities.ToggleLineComment(pumlComment.ReplacementText, 0, 0, DiagramDocumentMode.PlantUML);
        Assert.Equal("A -> B", pumlUn.ReplacementText);

        var sqlComment = EditorTextUtilities.ToggleLineComment("SELECT 1;", 0, 0, DiagramDocumentMode.SqlDdl);
        Assert.Equal("-- SELECT 1;", sqlComment.ReplacementText);

        var mdComment = EditorTextUtilities.ToggleLineComment("Draft note", 0, 0, DiagramDocumentMode.Markdown);
        Assert.Equal("<!-- Draft note -->", mdComment.ReplacementText);

        var yamlComment = EditorTextUtilities.ToggleLineComment("key: value", 0, 0, DiagramDocumentMode.JsonData, StructuredDataFlavor.Yaml);
        Assert.Equal("# key: value", yamlComment.ReplacementText);

        var dup = EditorTextUtilities.DuplicateLineOrSelection("one\ntwo", 2, 0);
        Assert.Equal("one\none\n", dup.ReplacementText);

        var movedDown = EditorTextUtilities.MoveLines("first\nsecond\nthird", 1, 0, EditorLineMoveDirection.Down);
        Assert.NotNull(movedDown);
        Assert.Equal("second\nfirst\n", movedDown.ReplacementText);

        var movedUp = EditorTextUtilities.MoveLines("first\nsecond\nthird", 7, 0, EditorLineMoveDirection.Up);
        Assert.NotNull(movedUp);
        Assert.Equal("second\nfirst\n", movedUp.ReplacementText);

        var smartNum = EditorTextUtilities.MarkdownSmartNewline("1. First step", 13, 0);
        Assert.NotNull(smartNum);
        Assert.Equal("\n2. ", smartNum.ReplacementText);

        var smartTask = EditorTextUtilities.MarkdownSmartNewline("- [x] Done task", 15, 0);
        Assert.NotNull(smartTask);
        Assert.Equal("\n- [ ] ", smartTask.ReplacementText);

        var smartExit = EditorTextUtilities.MarkdownSmartNewline("- ", 2, 0);
        Assert.NotNull(smartExit);
        Assert.Equal(string.Empty, smartExit.ReplacementText);
    }

    [Fact]
    public void MarkdownOutlineParser_IgnoresCodeFencesAndCountsWords()
    {
        const string md = """
            # Architecture Overview
            Intro words here.

            ```bash
            # Not a heading inside code fence
            echo hello
            ```

            ## Data Flow ##
            ### Retry Policy
            """;

        var outline = MarkdownOutlineParser.Parse(md);
        Assert.Equal(3, outline.Headings.Count);
        Assert.Equal(1, outline.Headings[0].Level);
        Assert.Equal("Architecture Overview", outline.Headings[0].Title);
        Assert.Equal("Data Flow", outline.Headings[1].Title);
        Assert.Equal(3, outline.Headings[2].Level);
        Assert.True(outline.WordCount > 0 && outline.ReadingMinutes >= 1);
    }

    [Fact]
    public void WorkspaceLint_AllowsQuotedAndSectionedIncludes()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"TopographIter7Lint-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        try
        {
            File.WriteAllText(Path.Combine(dir, "shared.puml"), "@startuml\n@enduml");
            const string src = "@startuml\n!include \"shared.puml\" ' comment\n!include shared.puml!MySub\n@enduml";
            var issues = WorkspaceLintEngine.LintFile(Path.Combine(dir, "main.puml"), src, dir);
            Assert.Empty(issues);
        }
        finally
        {
            try { Directory.Delete(dir, recursive: true); } catch { }
        }
    }
}
