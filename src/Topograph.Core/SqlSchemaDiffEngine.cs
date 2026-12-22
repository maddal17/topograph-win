using System.Text.RegularExpressions;

namespace Topograph.Core;

public sealed record SqlSchemaColumn(
    string Name,
    string DataType,
    bool IsNullable = true,
    bool IsPrimaryKey = false,
    bool IsUnique = false,
    string? DefaultValue = null,
    int Line = 1);

public sealed record SqlSchemaForeignKey(
    string? Name,
    string SourceColumn,
    string TargetTable,
    string TargetColumn,
    int Line = 1);

public sealed record SqlSchemaIndex(
    string Name,
    IReadOnlyList<string> Columns,
    bool IsUnique = false,
    int Line = 1);

public sealed class SqlSchemaTable
{
    public string Name { get; set; }
    public string? Schema { get; set; }
    public List<SqlSchemaColumn> Columns { get; set; }
    public List<SqlSchemaForeignKey> ForeignKeys { get; set; }
    public List<SqlSchemaIndex> Indexes { get; set; }
    public int Line { get; set; }

    public string CanonicalName => !string.IsNullOrEmpty(Schema) ? $"{Schema}.{Name}".ToLowerInvariant() : Name.ToLowerInvariant();
    public string DisplayName => !string.IsNullOrEmpty(Schema) ? $"{Schema}.{Name}" : Name;

    public SqlSchemaTable(
        string name,
        string? schema = null,
        List<SqlSchemaColumn>? columns = null,
        List<SqlSchemaForeignKey>? foreignKeys = null,
        List<SqlSchemaIndex>? indexes = null,
        int line = 1)
    {
        Name = name;
        Schema = schema;
        Columns = columns ?? [];
        ForeignKeys = foreignKeys ?? [];
        Indexes = indexes ?? [];
        Line = line;
    }
}

public sealed record SqlSchemaModel(IReadOnlyList<SqlSchemaTable> Tables);

public sealed record SqlSchemaDiffResult(DiagramDiffReport Report, string MigrationSql);

public static partial class SqlSchemaParser
{
    [GeneratedRegex(@"\bcreate\s+(?:or\s+replace\s+)?(?:unlogged\s+|temp(?:orary)?\s+)?table\s+(?:if\s+not\s+exists\s+)?([A-Za-z0-9_.""`\[\]-]+)\s*\(", RegexOptions.IgnoreCase | RegexOptions.Multiline)]
    private static partial Regex SqlCreateTableRegex();

    [GeneratedRegex(@"\bcreate\s+(unique\s+)?index\s+(?:concurrently\s+)?(?:if\s+not\s+exists\s+)?([A-Za-z0-9_.""`\[\]]+)\s+on\s+(?:only\s+)?([A-Za-z0-9_.""`\[\]]+)\s*(?:using\s+\w+\s*)?\(([^)]+)\)", RegexOptions.IgnoreCase | RegexOptions.Multiline)]
    private static partial Regex SqlCreateIndexRegex();

    [GeneratedRegex(@"\balter\s+table\s+(?:if\s+exists\s+)?(?:only\s+)?([A-Za-z0-9_.""`\[\]]+)\s+add\s+(?:constraint\s+([A-Za-z0-9_.""`\[\]]+)\s+)?foreign\s+key\s*\(([^)]+)\)\s*references\s+([A-Za-z0-9_.""`\[\]]+)\s*\(([^)]+)\)", RegexOptions.IgnoreCase | RegexOptions.Multiline)]
    private static partial Regex SqlAlterFkRegex();

    [GeneratedRegex(@"(?:constraint\s+([A-Za-z0-9_.""`\[\]]+)\s+)?foreign\s+key\s*\(([^)]+)\)\s*references\s+([A-Za-z0-9_.""`\[\]]+)\s*\(([^)]+)\)", RegexOptions.IgnoreCase)]
    private static partial Regex FkClauseRegex();

    [GeneratedRegex(@"(?:constraint\s+[A-Za-z0-9_.""`\[\]]+\s+)?primary\s+key\s*\(([^)]+)\)", RegexOptions.IgnoreCase)]
    private static partial Regex PkClauseRegex();

    [GeneratedRegex(@"\breferences\s+([A-Za-z0-9_.""`\[\]]+)\s*\(([^)]+)\)", RegexOptions.IgnoreCase)]
    private static partial Regex InlineRefRegex();

    [GeneratedRegex(@"\bdefault\s+('(?:''|[^'])*'|[^\s,]+)", RegexOptions.IgnoreCase)]
    private static partial Regex SqlDefaultRegex();

    [GeneratedRegex(@"^(""[^""]+""|`[^`]+`|\[[^\]]+\]|[A-Za-z_][A-Za-z0-9_$]*)\s+([\s\S]+)$")]
    private static partial Regex ColumnTokenRegex();

    [GeneratedRegex(@"\s+(?:not\s+null|null|primary\s+key|unique|default|references|check|constraint|generated|collate)\b", RegexOptions.IgnoreCase)]
    private static partial Regex ColumnStopRegex();

    [GeneratedRegex(@"^\s*table\s+([A-Za-z0-9_.""`\[\]-]+)(?:\s+as\s+[A-Za-z0-9_]+)?(?:\s*\[[^\]]*\])?\s*\{", RegexOptions.IgnoreCase | RegexOptions.Multiline)]
    private static partial Regex DbmlTableRegex();

    [GeneratedRegex(@"^\s*ref(?:\s+([A-Za-z0-9_.""`\[\]-]+))?\s*:\s*([A-Za-z0-9_.""`\[\]-]+)\.([A-Za-z0-9_.""`\[\]-]+)\s*([<>-]+)\s*([A-Za-z0-9_.""`\[\]-]+)\.([A-Za-z0-9_.""`\[\]-]+)", RegexOptions.IgnoreCase | RegexOptions.Multiline)]
    private static partial Regex DbmlStandaloneRefRegex();

    [GeneratedRegex(@"ref\s*:\s*[<>-]+\s*([A-Za-z0-9_.""`\[\]-]+)\.([A-Za-z0-9_.""`\[\]-]+)", RegexOptions.IgnoreCase)]
    private static partial Regex DbmlInlineRefRegex();

    [GeneratedRegex(@"default\s*:\s*(`[^`]*`|'[^']*'|[^,\]]+)", RegexOptions.IgnoreCase)]
    private static partial Regex DbmlDefaultRegex();

    [GeneratedRegex(@"name\s*:\s*['""]([^'""]+)['""]", RegexOptions.IgnoreCase)]
    private static partial Regex DbmlIndexNameRegex();

    [GeneratedRegex(@"\s+")]
    private static partial Regex MultiSpaceRegex();

    public static SqlSchemaModel Parse(string source)
    {
        var syntax = SqlDdlSupport.DetectSyntax(null, source ?? string.Empty);
        return syntax == SqlSchemaSyntax.Dbml ? ParseDbml(source ?? string.Empty) : ParseSql(source ?? string.Empty);
    }

    private static string CleanIdent(string raw) =>
        raw.Trim()
            .Replace("\"", "", StringComparison.Ordinal)
            .Replace("`", "", StringComparison.Ordinal)
            .Replace("[", "", StringComparison.Ordinal)
            .Replace("]", "", StringComparison.Ordinal);

    private static (string? Schema, string Name) SplitTableName(string raw)
    {
        var cleaned = CleanIdent(raw);
        int dot = cleaned.IndexOf('.');
        return dot >= 0 ? (cleaned[..dot], cleaned[(dot + 1)..]) : (null, cleaned);
    }

    private static int LineNumber(string text, int offset)
    {
        int limit = Math.Clamp(offset, 0, text.Length);
        int line = 1;
        for (int i = 0; i < limit; i++)
            if (text[i] == '\n') line++;
        return line;
    }

    private static int FindMatchingDelimiter(string text, int openIndex, char openChar, char closeChar)
    {
        int depth = 0, i = openIndex;
        bool inSingle = false, inDouble = false, inLineComment = false, inBlockComment = false;
        while (i < text.Length)
        {
            char c = text[i];
            char next = i + 1 < text.Length ? text[i + 1] : '\0';
            if (inLineComment) { if (c == '\n') inLineComment = false; i++; continue; }
            if (inBlockComment) { if (c == '*' && next == '/') { inBlockComment = false; i += 2; continue; } i++; continue; }
            if (inSingle) { if (c == '\'') { if (next == '\'') { i += 2; continue; } inSingle = false; } i++; continue; }
            if (inDouble) { if (c == '"') inDouble = false; i++; continue; }
            if ((c == '-' && next == '-') || (c == '/' && next == '/')) { inLineComment = true; i += 2; continue; }
            if (c == '/' && next == '*') { inBlockComment = true; i += 2; continue; }
            if (c == '\'') { inSingle = true; i++; continue; }
            if (c == '"') { inDouble = true; i++; continue; }
            if (c == openChar) depth++;
            else if (c == closeChar) { depth--; if (depth == 0) return i; }
            i++;
        }
        return -1;
    }

    private static List<(string Text, int Offset)> SplitTopLevelCommas(string body)
    {
        var parts = new List<(string, int)>();
        int segStart = 0, depth = 0, i = 0;
        bool inSingle = false, inDouble = false, inLineComment = false, inBlockComment = false;
        while (i < body.Length)
        {
            char c = body[i];
            char next = i + 1 < body.Length ? body[i + 1] : '\0';
            if (inLineComment) { if (c == '\n') inLineComment = false; i++; continue; }
            if (inBlockComment) { if (c == '*' && next == '/') { inBlockComment = false; i += 2; continue; } i++; continue; }
            if (inSingle) { if (c == '\'') { if (next == '\'') { i += 2; continue; } inSingle = false; } i++; continue; }
            if (inDouble) { if (c == '"') inDouble = false; i++; continue; }
            if (c == '-' && next == '-') { inLineComment = true; i += 2; continue; }
            if (c == '/' && next == '*') { inBlockComment = true; i += 2; continue; }
            if (c == '\'') { inSingle = true; i++; continue; }
            if (c == '"') { inDouble = true; i++; continue; }
            if (c == '(') depth++;
            else if (c == ')') depth = Math.Max(0, depth - 1);
            else if (c == ',' && depth == 0)
            {
                parts.Add((body[segStart..i], segStart));
                segStart = i + 1;
            }
            i++;
        }
        if (segStart < body.Length) parts.Add((body[segStart..], segStart));
        return parts;
    }

    private static string StripLeadingComments(string raw)
    {
        var text = raw;
        while (true)
        {
            text = text.Trim();
            if (text.StartsWith("--", StringComparison.Ordinal) || text.StartsWith("//", StringComparison.Ordinal))
            {
                int nl = text.IndexOf('\n');
                if (nl < 0) return string.Empty;
                text = text[(nl + 1)..];
            }
            else if (text.StartsWith("/*", StringComparison.Ordinal))
            {
                int end = text.IndexOf("*/", StringComparison.Ordinal);
                if (end < 0) return string.Empty;
                text = text[(end + 2)..];
            }
            else break;
        }
        return text;
    }

    private static SqlSchemaModel ParseSql(string source)
    {
        var tables = new List<SqlSchemaTable>();
        var tableIndexByKey = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        foreach (Match m in SqlCreateTableRegex().Matches(source))
        {
            var rawName = m.Groups[1].Value;
            var (schema, tName) = SplitTableName(rawName);
            int tableLine = LineNumber(source, m.Index);
            int openParenIdx = m.Index + m.Length - 1;
            int closeParenIdx = FindMatchingDelimiter(source, openParenIdx, '(', ')');
            if (closeParenIdx < 0) continue;

            int bodyStart = openParenIdx + 1;
            var body = source[bodyStart..closeParenIdx];
            var cols = new List<SqlSchemaColumn>();
            var fks = new List<SqlSchemaForeignKey>();
            var pkCols = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var part in SplitTopLevelCommas(body))
            {
                var cleaned = StripLeadingComments(part.Text);
                if (cleaned.Length == 0) continue;
                int partLine = LineNumber(source, bodyStart + part.Offset);
                var lower = cleaned.ToLowerInvariant();

                if (lower.StartsWith("primary key", StringComparison.Ordinal) || (lower.StartsWith("constraint ", StringComparison.Ordinal) && lower.Contains("primary key", StringComparison.Ordinal)))
                {
                    var pm = PkClauseRegex().Match(cleaned);
                    if (pm.Success)
                    {
                        foreach (var item in pm.Groups[1].Value.Split(','))
                            pkCols.Add(CleanIdent(item));
                    }
                    continue;
                }
                if (lower.StartsWith("foreign key", StringComparison.Ordinal) || (lower.StartsWith("constraint ", StringComparison.Ordinal) && lower.Contains("foreign key", StringComparison.Ordinal)))
                {
                    var fm = FkClauseRegex().Match(cleaned);
                    if (fm.Success)
                    {
                        var fkName = fm.Groups[1].Success ? CleanIdent(fm.Groups[1].Value) : null;
                        var srcCol = CleanIdent(fm.Groups[2].Value.Split(',')[0]);
                        var tgtTable = CleanIdent(fm.Groups[3].Value);
                        var tgtCol = CleanIdent(fm.Groups[4].Value.Split(',')[0]);
                        if (srcCol.Length > 0 && tgtTable.Length > 0)
                            fks.Add(new SqlSchemaForeignKey(fkName, srcCol, tgtTable, tgtCol, partLine));
                    }
                    continue;
                }
                if (lower.StartsWith("unique", StringComparison.Ordinal) || lower.StartsWith("check", StringComparison.Ordinal) ||
                    (lower.StartsWith("constraint ", StringComparison.Ordinal) && (lower.Contains("unique", StringComparison.Ordinal) || lower.Contains("check", StringComparison.Ordinal))))
                    continue;

                var tm = ColumnTokenRegex().Match(cleaned);
                if (!tm.Success) continue;
                var colName = CleanIdent(tm.Groups[1].Value);
                var rest = tm.Groups[2].Value.Trim();
                var restLower = rest.ToLowerInvariant();

                var sm = ColumnStopRegex().Match(rest);
                var dataType = sm.Success ? rest[..sm.Index].Trim() : rest;

                bool isPk = restLower.Contains("primary key", StringComparison.Ordinal);
                bool isNotNull = restLower.Contains("not null", StringComparison.Ordinal) || isPk;
                bool isUnique = restLower.Contains("unique", StringComparison.Ordinal);
                var dm = SqlDefaultRegex().Match(rest);
                string? defaultVal = dm.Success ? dm.Groups[1].Value : null;

                var rm = InlineRefRegex().Match(rest);
                if (rm.Success)
                {
                    fks.Add(new SqlSchemaForeignKey(null, colName, CleanIdent(rm.Groups[1].Value), CleanIdent(rm.Groups[2].Value), partLine));
                }

                cols.Add(new SqlSchemaColumn(colName, NormalizeType(dataType), !isNotNull, isPk, isUnique, defaultVal, partLine));
            }

            if (pkCols.Count > 0)
            {
                for (int i = 0; i < cols.Count; i++)
                {
                    if (pkCols.Contains(cols[i].Name))
                        cols[i] = cols[i] with { IsPrimaryKey = true, IsNullable = false };
                }
            }

            var table = new SqlSchemaTable(tName, schema, cols, fks, [], tableLine);
            tableIndexByKey[table.CanonicalName] = tables.Count;
            tableIndexByKey[table.Name.ToLowerInvariant()] = tables.Count;
            tables.Add(table);
        }

        foreach (Match m in SqlCreateIndexRegex().Matches(source))
        {
            bool isUnique = m.Groups[1].Success;
            var idxName = CleanIdent(m.Groups[2].Value);
            var rawTable = CleanIdent(m.Groups[3].Value).ToLowerInvariant();
            var cols = m.Groups[4].Value.Split(',')
                .Select(s => CleanIdent(s.Trim().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? string.Empty))
                .Where(s => s.Length > 0)
                .ToList();
            int idxLine = LineNumber(source, m.Index);
            var (_, shortName) = SplitTableName(rawTable);
            if (tableIndexByKey.TryGetValue(rawTable, out int ti) || tableIndexByKey.TryGetValue(shortName.ToLowerInvariant(), out ti))
                tables[ti].Indexes.Add(new SqlSchemaIndex(idxName, cols, isUnique, idxLine));
        }

        foreach (Match m in SqlAlterFkRegex().Matches(source))
        {
            var rawTable = CleanIdent(m.Groups[1].Value).ToLowerInvariant();
            var fkName = m.Groups[2].Success ? CleanIdent(m.Groups[2].Value) : null;
            var srcCol = CleanIdent(m.Groups[3].Value.Split(',')[0]);
            var tgtTable = CleanIdent(m.Groups[4].Value);
            var tgtCol = CleanIdent(m.Groups[5].Value.Split(',')[0]);
            int fkLine = LineNumber(source, m.Index);
            var (_, shortName) = SplitTableName(rawTable);
            if (tableIndexByKey.TryGetValue(rawTable, out int ti) || tableIndexByKey.TryGetValue(shortName.ToLowerInvariant(), out ti))
                tables[ti].ForeignKeys.Add(new SqlSchemaForeignKey(fkName, srcCol, tgtTable, tgtCol, fkLine));
        }

        return new SqlSchemaModel(tables);
    }

    private static SqlSchemaModel ParseDbml(string source)
    {
        var tables = new List<SqlSchemaTable>();
        var tableIndexByKey = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        foreach (Match m in DbmlTableRegex().Matches(source))
        {
            var (schema, tName) = SplitTableName(m.Groups[1].Value);
            int tableLine = LineNumber(source, m.Index);
            int openBraceIdx = m.Index + m.Length - 1;
            int closeBraceIdx = FindMatchingDelimiter(source, openBraceIdx, '{', '}');
            if (closeBraceIdx < 0) continue;

            var body = source[(openBraceIdx + 1)..closeBraceIdx].Replace("\r\n", "\n");
            var bodyLines = body.Split('\n');
            var cols = new List<SqlSchemaColumn>();
            var fks = new List<SqlSchemaForeignKey>();
            var idxs = new List<SqlSchemaIndex>();
            bool inIndexes = false;

            for (int off = 0; off < bodyLines.Length; off++)
            {
                int lineNum = tableLine + off;
                var trimmed = bodyLines[off].Trim();
                if (trimmed.Length == 0 || trimmed.StartsWith("//", StringComparison.Ordinal) ||
                    trimmed.StartsWith("Note:", StringComparison.OrdinalIgnoreCase))
                    continue;
                if (trimmed.StartsWith("indexes", StringComparison.OrdinalIgnoreCase) && trimmed.Contains('{'))
                {
                    inIndexes = true;
                    continue;
                }
                if (inIndexes)
                {
                    if (trimmed == "}") { inIndexes = false; continue; }
                    var colsPart = trimmed.Split('[')[0].Trim().Replace("(", "").Replace(")", "");
                    var cleanCols = colsPart.Split(',').Select(CleanIdent).Where(s => s.Length > 0).ToList();
                    bool isIdxUnique = trimmed.Contains("unique", StringComparison.OrdinalIgnoreCase);
                    var idxName = $"idx_{tName}_{string.Join("_", cleanCols)}";
                    var nm = DbmlIndexNameRegex().Match(trimmed);
                    if (nm.Success) idxName = nm.Groups[1].Value;
                    if (cleanCols.Count > 0) idxs.Add(new SqlSchemaIndex(idxName, cleanCols, isIdxUnique, lineNum));
                    continue;
                }

                var bracketParts = trimmed.Split('[');
                var head = bracketParts[0].Trim();
                var tokens = head.Split((char[]?)null, 2, StringSplitOptions.RemoveEmptyEntries);
                if (tokens.Length < 2) continue;

                var colName = CleanIdent(tokens[0]);
                var dataType = NormalizeType(tokens[1]);
                var settings = bracketParts.Length > 1 ? string.Join("[", bracketParts[1..]) : string.Empty;
                var settingsLower = settings.ToLowerInvariant();

                bool isPk = settingsLower.Contains("pk", StringComparison.Ordinal) || settingsLower.Contains("primary key", StringComparison.Ordinal);
                bool isNotNull = settingsLower.Contains("not null", StringComparison.Ordinal) || isPk;
                bool isUnique = settingsLower.Contains("unique", StringComparison.Ordinal);

                var dm = DbmlDefaultRegex().Match(settings);
                string? defaultVal = dm.Success ? dm.Groups[1].Value.Trim() : null;
                var rm = DbmlInlineRefRegex().Match(settings);
                if (rm.Success)
                    fks.Add(new SqlSchemaForeignKey(null, colName, CleanIdent(rm.Groups[1].Value), CleanIdent(rm.Groups[2].Value), lineNum));

                cols.Add(new SqlSchemaColumn(colName, dataType, !isNotNull, isPk, isUnique, defaultVal, lineNum));
            }

            var table = new SqlSchemaTable(tName, schema, cols, fks, idxs, tableLine);
            tableIndexByKey[table.CanonicalName] = tables.Count;
            tableIndexByKey[table.Name.ToLowerInvariant()] = tables.Count;
            tables.Add(table);
        }

        foreach (Match m in DbmlStandaloneRefRegex().Matches(source))
        {
            var fkName = m.Groups[1].Success ? CleanIdent(m.Groups[1].Value) : null;
            var srcTable = CleanIdent(m.Groups[2].Value).ToLowerInvariant();
            var srcCol = CleanIdent(m.Groups[3].Value);
            var tgtTable = CleanIdent(m.Groups[5].Value);
            var tgtCol = CleanIdent(m.Groups[6].Value);
            int lineNum = LineNumber(source, m.Index);
            var (_, shortSrc) = SplitTableName(srcTable);
            if (tableIndexByKey.TryGetValue(srcTable, out int ti) || tableIndexByKey.TryGetValue(shortSrc.ToLowerInvariant(), out ti))
                tables[ti].ForeignKeys.Add(new SqlSchemaForeignKey(fkName, srcCol, tgtTable, tgtCol, lineNum));
        }

        return new SqlSchemaModel(tables);
    }

    private static string NormalizeType(string raw) =>
        MultiSpaceRegex().Replace(raw.Trim(), " ").ToLowerInvariant();
}

public static class SqlSchemaDiffEngine
{
    public static string GenerateDdl(PgDatabaseCatalog catalog, string? schemaFilter = null)
    {
        var schemas = catalog.Schemas
            .Where(s => string.IsNullOrEmpty(schemaFilter) || string.Equals(s.Name, schemaFilter, StringComparison.OrdinalIgnoreCase))
            .ToList();

        var lines = new List<string>();
        var scopeDesc = !string.IsNullOrEmpty(schemaFilter) ? $"schema '{schemaFilter}'" : $"{schemas.Count} schema(s)";
        lines.Add($"-- Reverse-engineered from local PostgreSQL database '{catalog.Database}' ({scopeDesc})");
        lines.Add(string.Empty);

        var fkStatements = new List<string>();

        foreach (var schema in schemas)
        {
            if (schema.Name != "public")
            {
                lines.Add($"CREATE SCHEMA IF NOT EXISTS {PgSqlStatementHelper.QuoteIdent(schema.Name)};");
                lines.Add(string.Empty);
            }
            foreach (var table in schema.Tables)
            {
                var qualTable = table.Schema == "public"
                    ? PgSqlStatementHelper.QuoteIdent(table.Name)
                    : $"{PgSqlStatementHelper.QuoteIdent(table.Schema)}.{PgSqlStatementHelper.QuoteIdent(table.Name)}";
                lines.Add($"CREATE TABLE {qualTable} (");

                var colLines = new List<string>();
                var pkCols = table.Columns.Where(c => c.IsPrimaryKey).Select(c => PgSqlStatementHelper.QuoteIdent(c.Name)).ToList();

                foreach (var col in table.Columns)
                {
                    var parts = new List<string> { $"  {PgSqlStatementHelper.QuoteIdent(col.Name)} {col.DataType}" };
                    if (!col.IsNullable) parts.Add("NOT NULL");
                    if (pkCols.Count == 1 && col.IsPrimaryKey) parts.Add("PRIMARY KEY");
                    colLines.Add(string.Join(" ", parts));

                    if (!string.IsNullOrEmpty(col.ForeignKeyTarget))
                    {
                        int openP = col.ForeignKeyTarget.IndexOf('(');
                        int closeP = col.ForeignKeyTarget.IndexOf(')');
                        if (openP > 0 && closeP > openP)
                        {
                            var refTable = col.ForeignKeyTarget[..openP].Trim();
                            var refCol = col.ForeignKeyTarget[(openP + 1)..closeP].Trim();
                            var fkName = $"fk_{table.Name}_{col.Name}";
                            fkStatements.Add($"ALTER TABLE {qualTable} ADD CONSTRAINT {PgSqlStatementHelper.QuoteIdent(fkName)} FOREIGN KEY ({PgSqlStatementHelper.QuoteIdent(col.Name)}) REFERENCES {refTable} ({PgSqlStatementHelper.QuoteIdent(refCol)});");
                        }
                    }
                }

                if (pkCols.Count > 1)
                    colLines.Add($"  PRIMARY KEY ({string.Join(", ", pkCols)})");

                lines.Add(string.Join(",\n", colLines));
                lines.Add(");");
                lines.Add(string.Empty);
            }
        }

        if (fkStatements.Count > 0)
        {
            lines.Add("-- Foreign Keys");
            lines.AddRange(fkStatements);
            lines.Add(string.Empty);
        }

        return string.Join("\n", lines);
    }

    public static SqlSchemaDiffResult Diff(string baseSource, string targetSource)
    {
        var baseModel = SqlSchemaParser.Parse(baseSource);
        var targetModel = SqlSchemaParser.Parse(targetSource);

        var baseByKey = new Dictionary<string, SqlSchemaTable>(StringComparer.Ordinal);
        foreach (var t in baseModel.Tables) baseByKey.TryAdd(t.CanonicalName, t);
        var targetByKey = new Dictionary<string, SqlSchemaTable>(StringComparer.Ordinal);
        foreach (var t in targetModel.Tables) targetByKey.TryAdd(t.CanonicalName, t);

        var allKeys = new SortedSet<string>(baseByKey.Keys, StringComparer.Ordinal);
        allKeys.UnionWith(targetByKey.Keys);

        var items = new List<DiagramDiffItem>();
        var migration = new List<string>
        {
            "-- Generated by Topograph SQL Schema Diff",
            "-- Review statements marked DESTRUCTIVE before running against production.",
            string.Empty
        };

        int added = 0, removed = 0, modified = 0, unchanged = 0;

        foreach (var key in allKeys)
        {
            baseByKey.TryGetValue(key, out var bTable);
            targetByKey.TryGetValue(key, out var tTable);

            if (tTable is not null && bTable is null)
            {
                added++;
                items.Add(new DiagramDiffItem(
                    Id: $"table:add:{key}",
                    KindWire: "added",
                    ElementType: "Table",
                    Label: tTable.DisplayName,
                    Summary: $"{tTable.Columns.Count} column(s)",
                    TargetLine: tTable.Line));
                migration.Add(RenderCreateTableSql(tTable));
                foreach (var idx in tTable.Indexes)
                {
                    var uniq = idx.IsUnique ? "UNIQUE " : string.Empty;
                    migration.Add($"CREATE {uniq}INDEX IF NOT EXISTS {PgSqlStatementHelper.QuoteIdent(idx.Name)} ON {tTable.DisplayName} ({string.Join(", ", idx.Columns.Select(PgSqlStatementHelper.QuoteIdent))});");
                }
                if (tTable.Indexes.Count > 0) migration.Add(string.Empty);
                continue;
            }

            if (bTable is not null && tTable is null)
            {
                removed++;
                items.Add(new DiagramDiffItem(
                    Id: $"table:rm:{key}",
                    KindWire: "removed",
                    ElementType: "Table",
                    Label: bTable.DisplayName,
                    Summary: $"Table dropped ({bTable.Columns.Count} cols)",
                    BaseLine: bTable.Line));
                migration.Add("-- REVIEW (destructive):");
                migration.Add($"DROP TABLE IF EXISTS {bTable.DisplayName};");
                migration.Add(string.Empty);
                continue;
            }

            if (bTable is null || tTable is null) continue;
            bool tableHadChanges = false;

            var bCols = new Dictionary<string, SqlSchemaColumn>(StringComparer.Ordinal);
            foreach (var c in bTable.Columns) bCols.TryAdd(c.Name.ToLowerInvariant(), c);
            var tCols = new Dictionary<string, SqlSchemaColumn>(StringComparer.Ordinal);
            foreach (var c in tTable.Columns) tCols.TryAdd(c.Name.ToLowerInvariant(), c);

            var allCKeys = new SortedSet<string>(bCols.Keys, StringComparer.Ordinal);
            allCKeys.UnionWith(tCols.Keys);
            foreach (var cKey in allCKeys)
            {
                bCols.TryGetValue(cKey, out var bc);
                tCols.TryGetValue(cKey, out var tc);
                if (tc is not null && bc is null)
                {
                    tableHadChanges = true;
                    added++;
                    items.Add(new DiagramDiffItem(
                        Id: $"col:add:{key}.{cKey}",
                        KindWire: "added",
                        ElementType: "Column",
                        Label: $"{tTable.DisplayName}.{tc.Name}",
                        Summary: $"{tc.DataType}{(tc.IsNullable ? "" : " NOT NULL")}",
                        TargetLine: tc.Line));
                    var stmt = $"ALTER TABLE {tTable.DisplayName} ADD COLUMN {PgSqlStatementHelper.QuoteIdent(tc.Name)} {tc.DataType}";
                    if (tc.DefaultValue is not null) stmt += $" DEFAULT {tc.DefaultValue}";
                    if (!tc.IsNullable) stmt += " NOT NULL";
                    migration.Add(stmt + ";");
                }
                else if (bc is not null && tc is null)
                {
                    tableHadChanges = true;
                    removed++;
                    items.Add(new DiagramDiffItem(
                        Id: $"col:rm:{key}.{cKey}",
                        KindWire: "removed",
                        ElementType: "Column",
                        Label: $"{bTable.DisplayName}.{bc.Name}",
                        Summary: $"Column dropped ({bc.DataType})",
                        BaseLine: bc.Line));
                    migration.Add("-- REVIEW (destructive):");
                    migration.Add($"ALTER TABLE {tTable.DisplayName} DROP COLUMN IF EXISTS {PgSqlStatementHelper.QuoteIdent(bc.Name)};");
                }
                else if (bc is not null && tc is not null)
                {
                    var propDiffs = new List<DiagramPropertyDiff>();
                    if (bc.DataType != tc.DataType)
                    {
                        propDiffs.Add(new DiagramPropertyDiff("type", bc.DataType, tc.DataType));
                        migration.Add($"ALTER TABLE {tTable.DisplayName} ALTER COLUMN {PgSqlStatementHelper.QuoteIdent(tc.Name)} TYPE {tc.DataType};");
                    }
                    if (bc.IsNullable != tc.IsNullable)
                    {
                        propDiffs.Add(new DiagramPropertyDiff("nullable", bc.IsNullable ? "NULL" : "NOT NULL", tc.IsNullable ? "NULL" : "NOT NULL"));
                        migration.Add($"ALTER TABLE {tTable.DisplayName} ALTER COLUMN {PgSqlStatementHelper.QuoteIdent(tc.Name)} {(tc.IsNullable ? "DROP NOT NULL" : "SET NOT NULL")};");
                    }
                    if (bc.IsPrimaryKey != tc.IsPrimaryKey)
                    {
                        propDiffs.Add(new DiagramPropertyDiff("primaryKey", bc.IsPrimaryKey ? "PK" : "\u2014", tc.IsPrimaryKey ? "PK" : "\u2014"));
                    }
                    if (bc.DefaultValue != tc.DefaultValue)
                    {
                        propDiffs.Add(new DiagramPropertyDiff("default", bc.DefaultValue ?? "none", tc.DefaultValue ?? "none"));
                        if (tc.DefaultValue is not null)
                            migration.Add($"ALTER TABLE {tTable.DisplayName} ALTER COLUMN {PgSqlStatementHelper.QuoteIdent(tc.Name)} SET DEFAULT {tc.DefaultValue};");
                        else
                            migration.Add($"ALTER TABLE {tTable.DisplayName} ALTER COLUMN {PgSqlStatementHelper.QuoteIdent(tc.Name)} DROP DEFAULT;");
                    }
                    if (propDiffs.Count > 0)
                    {
                        tableHadChanges = true;
                        modified++;
                        items.Add(new DiagramDiffItem(
                            Id: $"col:mod:{key}.{cKey}",
                            KindWire: "modified",
                            ElementType: "Column",
                            Label: $"{tTable.DisplayName}.{tc.Name}",
                            Summary: string.Join(", ", propDiffs.Select(d => d.Field)) + " changed",
                            PropertyDiffs: propDiffs,
                            BaseLine: bc.Line,
                            TargetLine: tc.Line));
                    }
                    else
                    {
                        unchanged++;
                    }
                }
            }

            static string FkKey(SqlSchemaForeignKey fk) => $"{fk.SourceColumn.ToLowerInvariant()}->{fk.TargetTable.ToLowerInvariant()}.{fk.TargetColumn.ToLowerInvariant()}";
            var bFks = new Dictionary<string, SqlSchemaForeignKey>(StringComparer.Ordinal);
            foreach (var fk in bTable.ForeignKeys) bFks.TryAdd(FkKey(fk), fk);
            var tFks = new Dictionary<string, SqlSchemaForeignKey>(StringComparer.Ordinal);
            foreach (var fk in tTable.ForeignKeys) tFks.TryAdd(FkKey(fk), fk);

            var allFkIds = new SortedSet<string>(bFks.Keys, StringComparer.Ordinal);
            allFkIds.UnionWith(tFks.Keys);
            foreach (var fkId in allFkIds)
            {
                bFks.TryGetValue(fkId, out var bfk);
                tFks.TryGetValue(fkId, out var tfk);
                if (tfk is not null && bfk is null)
                {
                    tableHadChanges = true;
                    added++;
                    var cName = tfk.Name ?? $"fk_{tTable.Name}_{tfk.SourceColumn}";
                    items.Add(new DiagramDiffItem(
                        Id: $"fk:add:{key}.{fkId}",
                        KindWire: "added",
                        ElementType: "Foreign Key",
                        Label: $"{tTable.DisplayName}.{tfk.SourceColumn} \u2192 {tfk.TargetTable}.{tfk.TargetColumn}",
                        Summary: cName,
                        TargetLine: tfk.Line));
                    migration.Add($"ALTER TABLE {tTable.DisplayName} ADD CONSTRAINT {PgSqlStatementHelper.QuoteIdent(cName)} FOREIGN KEY ({PgSqlStatementHelper.QuoteIdent(tfk.SourceColumn)}) REFERENCES {tfk.TargetTable} ({PgSqlStatementHelper.QuoteIdent(tfk.TargetColumn)});");
                }
                else if (bfk is not null && tfk is null)
                {
                    tableHadChanges = true;
                    removed++;
                    var cName = bfk.Name ?? $"fk_{bTable.Name}_{bfk.SourceColumn}";
                    items.Add(new DiagramDiffItem(
                        Id: $"fk:rm:{key}.{fkId}",
                        KindWire: "removed",
                        ElementType: "Foreign Key",
                        Label: $"{bTable.DisplayName}.{bfk.SourceColumn} \u2192 {bfk.TargetTable}.{bfk.TargetColumn}",
                        Summary: "Constraint removed",
                        BaseLine: bfk.Line));
                    migration.Add("-- REVIEW (destructive):");
                    migration.Add($"ALTER TABLE {tTable.DisplayName} DROP CONSTRAINT IF EXISTS {PgSqlStatementHelper.QuoteIdent(cName)};");
                }
            }

            static string IdxKey(SqlSchemaIndex idx) => $"{(idx.IsUnique ? "u" : "n")}:{string.Join(",", idx.Columns.Select(c => c.ToLowerInvariant()))}";
            var bIdxs = new Dictionary<string, SqlSchemaIndex>(StringComparer.Ordinal);
            foreach (var idx in bTable.Indexes) bIdxs.TryAdd(IdxKey(idx), idx);
            var tIdxs = new Dictionary<string, SqlSchemaIndex>(StringComparer.Ordinal);
            foreach (var idx in tTable.Indexes) tIdxs.TryAdd(IdxKey(idx), idx);

            var allIdxKeys = new SortedSet<string>(bIdxs.Keys, StringComparer.Ordinal);
            allIdxKeys.UnionWith(tIdxs.Keys);
            foreach (var ik in allIdxKeys)
            {
                bIdxs.TryGetValue(ik, out var bi);
                tIdxs.TryGetValue(ik, out var ti);
                if (ti is not null && bi is null)
                {
                    tableHadChanges = true;
                    added++;
                    items.Add(new DiagramDiffItem(
                        Id: $"idx:add:{key}.{ik}",
                        KindWire: "added",
                        ElementType: ti.IsUnique ? "Unique Index" : "Index",
                        Label: $"{tTable.DisplayName} ({string.Join(", ", ti.Columns)})",
                        Summary: ti.Name,
                        TargetLine: ti.Line));
                    var uniq = ti.IsUnique ? "UNIQUE " : string.Empty;
                    migration.Add($"CREATE {uniq}INDEX IF NOT EXISTS {PgSqlStatementHelper.QuoteIdent(ti.Name)} ON {tTable.DisplayName} ({string.Join(", ", ti.Columns.Select(PgSqlStatementHelper.QuoteIdent))});");
                }
                else if (bi is not null && ti is null)
                {
                    tableHadChanges = true;
                    removed++;
                    items.Add(new DiagramDiffItem(
                        Id: $"idx:rm:{key}.{ik}",
                        KindWire: "removed",
                        ElementType: bi.IsUnique ? "Unique Index" : "Index",
                        Label: $"{bTable.DisplayName} ({string.Join(", ", bi.Columns)})",
                        Summary: "Index dropped",
                        BaseLine: bi.Line));
                    migration.Add($"DROP INDEX IF EXISTS {PgSqlStatementHelper.QuoteIdent(bi.Name)};");
                }
            }

            if (!tableHadChanges) unchanged++;
        }

        if (added + removed + modified == 0)
            migration.Add("-- Schemas are identical; no migration statements required.");

        var report = new DiagramDiffReport(
            FormatWire: "sqlDDL",
            StrategyWire: CompareStrategy.SqlSchemaDiff.WireValue(),
            AlignOffsetX: 0,
            AlignOffsetY: 0,
            Counts: new DiagramDiffCounts(added, removed, modified, 0, unchanged),
            Items: items,
            UnchangedBaseIds: [],
            UnchangedTargetIds: [],
            MatchedIdPairs: new Dictionary<string, string>(),
            Warnings: []);
        return new SqlSchemaDiffResult(report, string.Join("\n", migration) + "\n");
    }

    private static string RenderCreateTableSql(SqlSchemaTable table)
    {
        var outLines = new List<string> { $"CREATE TABLE {table.DisplayName} (" };
        var bodyLines = new List<string>();
        var pkCols = table.Columns.Where(c => c.IsPrimaryKey).Select(c => PgSqlStatementHelper.QuoteIdent(c.Name)).ToList();
        foreach (var col in table.Columns)
        {
            var parts = new List<string> { $"  {PgSqlStatementHelper.QuoteIdent(col.Name)} {col.DataType}" };
            if (!col.IsNullable) parts.Add("NOT NULL");
            if (col.DefaultValue is not null) parts.Add($"DEFAULT {col.DefaultValue}");
            if (pkCols.Count == 1 && col.IsPrimaryKey) parts.Add("PRIMARY KEY");
            bodyLines.Add(string.Join(" ", parts));
        }
        if (pkCols.Count > 1)
            bodyLines.Add($"  PRIMARY KEY ({string.Join(", ", pkCols)})");
        foreach (var fk in table.ForeignKeys)
        {
            var cname = fk.Name ?? $"fk_{table.Name}_{fk.SourceColumn}";
            bodyLines.Add($"  CONSTRAINT {PgSqlStatementHelper.QuoteIdent(cname)} FOREIGN KEY ({PgSqlStatementHelper.QuoteIdent(fk.SourceColumn)}) REFERENCES {fk.TargetTable} ({PgSqlStatementHelper.QuoteIdent(fk.TargetColumn)})");
        }
        outLines.Add(string.Join(",\n", bodyLines));
        outLines.Add(");");
        outLines.Add(string.Empty);
        return string.Join("\n", outLines);
    }
}
