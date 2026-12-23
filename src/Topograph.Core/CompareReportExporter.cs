using System.Net;
using System.Text;

namespace Topograph.Core;

public static class CompareReportExporter
{
    public static string ToMarkdown(
        DiagramDiffReport report,
        string baseLabel,
        string targetLabel,
        string? migrationSql = null)
    {
        var lines = new List<string>
        {
            $"# Compare Report: {baseLabel} \u2192 {targetLabel}",
            string.Empty,
            $"- **Format:** {FormatDisplayName(report.FormatWire)}",
            $"- **Strategy:** {report.Strategy.DisplayName()}",
            $"- **Summary:** +{report.Counts.Added} added \u00B7 \u2212{report.Counts.Removed} removed \u00B7 ~{report.Counts.Modified} modified \u00B7 \u2194{report.Counts.Moved} moved \u00B7 {report.Counts.Unchanged} unchanged"
        };

        if (report.Warnings.Count > 0)
        {
            lines.Add(string.Empty);
            lines.Add("## Warnings");
            foreach (var w in report.Warnings)
                lines.Add($"- {w}");
        }

        lines.Add(string.Empty);
        lines.Add("## Changes");
        if (report.Items.Count == 0)
        {
            lines.Add("_No structural differences detected._");
        }
        else
        {
            lines.Add("| Change | Type | Element | Summary |");
            lines.Add("|---|---|---|---|");
            foreach (var item in report.Items)
            {
                var lbl = item.Label.Replace("|", "\\|", StringComparison.Ordinal);
                var sum = item.Summary.Replace("|", "\\|", StringComparison.Ordinal);
                lines.Add($"| `{item.Kind.BadgeSymbol()}` {item.Kind.DisplayTitle()} | {item.ElementType} | {lbl} | {sum} |");
            }
        }

        if (!string.IsNullOrWhiteSpace(migrationSql))
        {
            lines.Add(string.Empty);
            lines.Add("## Generated SQL Migration");
            lines.Add("```sql");
            lines.Add(migrationSql.Trim());
            lines.Add("```");
        }

        return string.Join('\n', lines) + "\n";
    }

    public static string ToHtml(
        DiagramDiffReport report,
        string baseLabel,
        string targetLabel,
        string? migrationSql = null)
    {
        static string Esc(string s) => WebUtility.HtmlEncode(s);

        var rows = new StringBuilder();
        foreach (var item in report.Items)
        {
            var color = item.Kind switch
            {
                DiagramDiffKind.Added => "#16a34a",
                DiagramDiffKind.Removed => "#dc2626",
                DiagramDiffKind.Modified => "#d97706",
                DiagramDiffKind.Moved => "#2563eb",
                _ => "#475569"
            };
            rows.AppendLine(
                $"<tr><td style=\"color:{color};font-weight:600;white-space:nowrap;\">{Esc(item.Kind.BadgeSymbol())} {Esc(item.Kind.DisplayTitle())}</td><td>{Esc(item.ElementType)}</td><td><code>{Esc(item.Label)}</code></td><td>{Esc(item.Summary)}</td></tr>");
        }

        var sqlBlock = string.IsNullOrWhiteSpace(migrationSql)
            ? string.Empty
            : $"<h2>Generated SQL Migration</h2><pre><code>{Esc(migrationSql.Trim())}</code></pre>";

        var tableHtml = report.Items.Count == 0
            ? "<p><em>No structural differences detected.</em></p>"
            : $"<table><thead><tr><th>Change</th><th>Type</th><th>Element</th><th>Summary</th></tr></thead><tbody>\n{rows}</tbody></table>";

        return $$"""
            <!DOCTYPE html>
            <html lang="en">
            <head>
            <meta charset="utf-8" />
            <title>Compare Report: {{Esc(baseLabel)}} &#8594; {{Esc(targetLabel)}}</title>
            <style>
              body { font-family: -apple-system, BlinkMacSystemFont, "Segoe UI", Helvetica, Arial, sans-serif; max-width: 960px; margin: 28px auto; padding: 0 24px; color: #1f2328; line-height: 1.5; }
              h1 { font-size: 20px; border-bottom: 1px solid #d0d7de; padding-bottom: 8px; }
              .stats { display: flex; gap: 10px; margin: 14px 0 18px; font-size: 13px; flex-wrap: wrap; }
              .pill { padding: 3px 10px; border-radius: 999px; background: #f3f4f6; border: 1px solid #d0d7de; font-weight: 600; }
              table { width: 100%; border-collapse: collapse; margin-top: 8px; }
              th, td { border: 1px solid #d0d7de; padding: 7px 10px; text-align: left; font-size: 13px; }
              th { background: #f6f8fa; }
              pre { background: #f6f8fa; border: 1px solid #d0d7de; border-radius: 8px; padding: 12px; overflow-x: auto; font-size: 12px; }
            </style>
            </head>
            <body>
              <h1>Compare Report: {{Esc(baseLabel)}} &#8594; {{Esc(targetLabel)}}</h1>
              <div class="stats">
                <span class="pill">{{Esc(FormatDisplayName(report.FormatWire))}}</span>
                <span class="pill" style="color:#16a34a;">+{{report.Counts.Added}} Added</span>
                <span class="pill" style="color:#dc2626;">&#8722;{{report.Counts.Removed}} Removed</span>
                <span class="pill" style="color:#d97706;">~{{report.Counts.Modified}} Modified</span>
                <span class="pill" style="color:#2563eb;">&#8596;{{report.Counts.Moved}} Moved</span>
              </div>
              {{tableHtml}}
              {{sqlBlock}}
            </body>
            </html>
            """;
    }

    private static string FormatDisplayName(string wire) => (wire ?? string.Empty).ToLowerInvariant() switch
    {
        "plantuml" => "PlantUML",
        "bpmn" => "BPMN 2.0",
        "mermaid" => "Mermaid",
        "sqlddl" => "SQL / DBML",
        "swagger" => "OpenAPI / Swagger",
        "jsondata" => "JSON / Data",
        "markdown" => "Markdown",
        "whiteboard" => "Whiteboard",
        _ => string.IsNullOrEmpty(wire) ? "Document" : wire
    };
}
