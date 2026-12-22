using System.Text.RegularExpressions;

namespace Topograph.Core;

public enum PlantUmlTokenKind
{
    Directive,
    Preprocessor,
    TypeKeyword,
    Keyword,
    Skinparam,
    Arrow,
    String,
    Comment,
    ColorHex
}

public readonly record struct HighlightToken(int Start, int Length, PlantUmlTokenKind Kind);

public static partial class PlantUmlSyntaxHighlighter
{
    public static List<HighlightToken> Tokenize(string text)
    {
        if (string.IsNullOrEmpty(text)) return [];

        var occupied = new bool[text.Length];
        var tokens = new List<HighlightToken>();

        void ClaimMatches(Regex regex, PlantUmlTokenKind kind)
        {
            foreach (Match m in regex.Matches(text))
            {
                if (!m.Success || m.Length <= 0) continue;
                int start = m.Index;
                int end = start + m.Length;
                bool overlap = false;
                for (int i = start; i < end; i++)
                {
                    if (occupied[i])
                    {
                        overlap = true;
                        break;
                    }
                }
                if (overlap) continue;
                for (int i = start; i < end; i++)
                {
                    occupied[i] = true;
                }
                tokens.Add(new HighlightToken(start, m.Length, kind));
            }
        }

        ClaimMatches(BlockCommentRegex(), PlantUmlTokenKind.Comment);
        ClaimMatches(SingleLineCommentRegex(), PlantUmlTokenKind.Comment);
        ClaimMatches(StringRegex(), PlantUmlTokenKind.String);
        ClaimMatches(DirectiveRegex(), PlantUmlTokenKind.Directive);
        ClaimMatches(PreprocessorRegex(), PlantUmlTokenKind.Preprocessor);
        ClaimMatches(ColorHexRegex(), PlantUmlTokenKind.ColorHex);
        ClaimMatches(ArrowRegex(), PlantUmlTokenKind.Arrow);
        ClaimMatches(SkinparamRegex(), PlantUmlTokenKind.Skinparam);
        ClaimMatches(TypeKeywordRegex(), PlantUmlTokenKind.TypeKeyword);
        ClaimMatches(ControlKeywordRegex(), PlantUmlTokenKind.Keyword);

        return tokens;
    }

    [GeneratedRegex(@"/'[\s\S]*?'/")]
    private static partial Regex BlockCommentRegex();

    [GeneratedRegex(@"^\s*'.*$", RegexOptions.Multiline)]
    private static partial Regex SingleLineCommentRegex();

    [GeneratedRegex("\"[^\"\\r\\n]*\"")]
    private static partial Regex StringRegex();

    [GeneratedRegex(@"@(?:start|end)[A-Za-z0-9_]+", RegexOptions.IgnoreCase)]
    private static partial Regex DirectiveRegex();

    [GeneratedRegex(@"^\s*![A-Za-z_][A-Za-z0-9_]*|</?style>", RegexOptions.IgnoreCase | RegexOptions.Multiline)]
    private static partial Regex PreprocessorRegex();

    [GeneratedRegex(@"#[0-9A-Fa-f]{6}\b|#[0-9A-Fa-f]{3}\b")]
    private static partial Regex ColorHexRegex();

    [GeneratedRegex(@"<\|--|--\|>|\*--|o--|o\.\.|\*\.\.|<\.\.|\.\.>|<-->|<->|-->|<--|->|<-|--|\.\.")]
    private static partial Regex ArrowRegex();

    [GeneratedRegex(@"\b(?:actor|participant|boundary|control|entity|database|collections|queue|class|interface|abstract|enum|annotation|struct|package|namespace|node|cloud|component|artifact|folder|frame|rectangle|card|storage|usecase|state|object|map)\b", RegexOptions.IgnoreCase)]
    private static partial Regex TypeKeywordRegex();

    [GeneratedRegex(@"\b(?:scale|title|caption|header|footer|legend|note|as|over|left|right|top|bottom|of|on|activate|deactivate|destroy|create|return|autonumber|newpage|box|group|alt|else|opt|loop|par|break|critical|ref|end|hide|show|remove|together|direction|to|if|then|endif|fork|again|while|endwhile|repeat|start|stop|detach|width|height)\b", RegexOptions.IgnoreCase)]
    private static partial Regex ControlKeywordRegex();

    [GeneratedRegex(@"\bskinparam\b", RegexOptions.IgnoreCase)]
    private static partial Regex SkinparamRegex();
}
