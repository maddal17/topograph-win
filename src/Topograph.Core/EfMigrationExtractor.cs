using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Topograph.Core;

public sealed record EfExtractionResult(
    string Sql,
    List<string> Schemas,
    int TableCount,
    int RelationCount,
    int EnumCount,
    int SnapshotCount,
    List<string> Warnings);

/// <summary>
/// Static, zero-dependency extractor converting EF Core *ModelSnapshot.cs files or raw .sql migration
/// directories into executable PostgreSQL copy-image DDL scripts.
/// </summary>
public static partial class EfMigrationExtractor
{
    private static readonly HashSet<string> PgSystemColumns = new(StringComparer.OrdinalIgnoreCase)
    {
        "xmin", "xmax", "cmin", "cmax", "ctid", "tableoid"
    };

    private static readonly HashSet<string> ClrValueTypes = new(StringComparer.Ordinal)
    {
        "int", "long", "short", "byte", "sbyte", "uint", "ulong", "ushort",
        "bool", "decimal", "double", "float", "Guid", "DateTime",
        "DateTimeOffset", "DateOnly", "TimeOnly", "TimeSpan", "char",
        "System.Guid", "System.DateTime", "System.DateTimeOffset",
        "System.DateOnly", "System.TimeOnly", "System.TimeSpan"
    };

    private static readonly HashSet<string> PgReservedWords = new(StringComparer.OrdinalIgnoreCase)
    {
        "all", "analyse", "analyze", "and", "any", "array", "as", "asc", "asymmetric",
        "authorization", "binary", "both", "case", "cast", "check", "collate", "column",
        "constraint", "create", "default", "deferrable", "desc", "distinct", "do", "else",
        "end", "except", "false", "fetch", "for", "foreign", "from", "grant", "group",
        "having", "in", "initially", "intersect", "into", "is", "isnull", "join", "leading",
        "left", "limit", "localtime", "localtimestamp", "not", "notnull", "null", "offset",
        "on", "only", "or", "order", "outer", "over", "primary", "references", "returning",
        "right", "select", "session_user", "similar", "some", "symmetric", "table", "then",
        "to", "trailing", "true", "union", "unique", "user", "using", "variadic", "when", "where", "window"
    };

    private sealed class ColumnDef
    {
        public string PropertyName { get; set; } = string.Empty;
        public string ColumnName { get; set; } = string.Empty;
        public string SqlType { get; set; } = "text";
        public bool NotNull { get; set; }
        public bool IsIdentity { get; set; }
        public bool IsSerial { get; set; }
        public string? DefaultValueSql { get; set; }
        public string? Comment { get; set; }
        public bool IsSystem { get; set; }
    }

    private sealed class IndexDef
    {
        public List<string> Properties { get; set; } = [];
        public string? Name { get; set; }
        public bool Unique { get; set; }
        public string? Filter { get; set; }
        public List<bool> DescendingFlags { get; set; } = [];
    }

    private sealed record CheckDef(string Name, string Expression);
    private sealed record KeyDef(string? Name, List<string> Properties);

    private sealed class ForeignKeyDef
    {
        public string DependentEntity { get; set; } = string.Empty;
        public string PrincipalEntity { get; set; } = string.Empty;
        public List<string> DependentProperties { get; set; } = [];
        public List<string>? PrincipalProperties { get; set; }
        public string? ConstraintName { get; set; }
        public string? OnDelete { get; set; }
    }

    private sealed record EnumDef(string Schema, string Name, List<string> Values);

    private sealed class EntityDef(string fullName)
    {
        public string FullName { get; } = fullName;
        public string? TableName { get; set; }
        public string? SchemaName { get; set; }
        public string? Comment { get; set; }
        public Dictionary<string, ColumnDef> Columns { get; } = new(StringComparer.Ordinal);
        public List<string> ColumnOrder { get; } = [];
        public KeyDef? PrimaryKey { get; set; }
        public List<KeyDef> AlternateKeys { get; } = [];
        public List<IndexDef> Indexes { get; } = [];
        public List<CheckDef> Checks { get; } = [];
        public HashSet<string> RequiredNavigations { get; } = new(StringComparer.Ordinal);
        public List<ForeignKeyDef> ForeignKeys { get; } = [];

        public void UpsertColumn(ColumnDef col)
        {
            if (col.IsSystem) return;
            if (!Columns.ContainsKey(col.PropertyName))
            {
                if (Columns.Values.Any(c => string.Equals(c.ColumnName, col.ColumnName, StringComparison.Ordinal)))
                    return;
                ColumnOrder.Add(col.PropertyName);
            }
            Columns[col.PropertyName] = col;
        }
    }

    private sealed record EntityBlock(string FullName, string VarName, string Body);

    public static EfExtractionResult Extract(string path, bool idempotent = true)
    {
        var fullPath = Path.GetFullPath(path);
        bool isFile = File.Exists(fullPath);
        bool isDir = Directory.Exists(fullPath);
        if (!isFile && !isDir)
            throw new FileNotFoundException($"Path not found: {fullPath}");

        if (isFile)
        {
            var content = File.ReadAllText(fullPath, Encoding.UTF8);
            var fileName = Path.GetFileName(fullPath);
            if (string.Equals(Path.GetExtension(fullPath), ".sql", StringComparison.OrdinalIgnoreCase))
            {
                var summary = SqlDdlValidator.QuickSummary(content, fullPath);
                return new EfExtractionResult(
                    Sql: $"-- Combined SQL Migration: {fileName}\n\n{content}\n",
                    Schemas: [],
                    TableCount: summary.TableCount,
                    RelationCount: summary.RelationCount,
                    EnumCount: 0,
                    SnapshotCount: 0,
                    Warnings: []);
            }
            return ExtractFromSnapshots([(fileName, content)], idempotent);
        }

        var snapshotFiles = new List<string>();
        var sqlFiles = new List<string>();
        foreach (var file in Directory.EnumerateFiles(fullPath, "*", SearchOption.AllDirectories))
        {
            var norm = file.Replace('\\', '/').ToLowerInvariant();
            if (norm.Contains("/bin/", StringComparison.Ordinal)
                || norm.Contains("/obj/", StringComparison.Ordinal)
                || norm.Contains("/node_modules/", StringComparison.Ordinal))
            {
                continue;
            }
            var name = Path.GetFileName(file);
            if (name.StartsWith('.')) continue;
            if (name.EndsWith("ModelSnapshot.cs", StringComparison.Ordinal))
                snapshotFiles.Add(file);
            else if (name.EndsWith(".sql", StringComparison.OrdinalIgnoreCase))
                sqlFiles.Add(file);
        }

        snapshotFiles.Sort(StringComparer.OrdinalIgnoreCase);
        sqlFiles.Sort(StringComparer.OrdinalIgnoreCase);

        if (snapshotFiles.Count > 0)
        {
            var loaded = snapshotFiles.Select(f => (Path.GetFileName(f), File.ReadAllText(f, Encoding.UTF8))).ToList();
            return ExtractFromSnapshots(loaded, idempotent);
        }

        if (sqlFiles.Count > 0)
        {
            var chunks = new List<string> { $"-- Combined raw SQL migrations from {Path.GetFileName(fullPath)}" };
            foreach (var f in sqlFiles)
            {
                var body = File.ReadAllText(f, Encoding.UTF8).Trim();
                chunks.Add($"\n-- ════════════════════════════════════════\n-- File: {Path.GetFileName(f)}\n-- ════════════════════════════════════════\n{body}\n");
            }
            var combined = string.Join('\n', chunks);
            var summary = SqlDdlValidator.QuickSummary(combined, "combined.sql");
            return new EfExtractionResult(
                Sql: combined,
                Schemas: [],
                TableCount: summary.TableCount,
                RelationCount: summary.RelationCount,
                EnumCount: 0,
                SnapshotCount: 0,
                Warnings: []);
        }

        throw new FileNotFoundException($"No EF Core *ModelSnapshot.cs or .sql migration files found in {fullPath}.");
    }

    public static EfExtractionResult ExtractFromSnapshotContent(string content, string name = "Snapshot", bool idempotent = true) =>
        ExtractFromSnapshots([(name, content)], idempotent);

    private static EfExtractionResult ExtractFromSnapshots(List<(string Name, string Content)> snapshots, bool idempotent)
    {
        var allEnums = new List<EnumDef>();
        var allEntities = new Dictionary<string, EntityDef>(StringComparer.Ordinal);
        var entityOrder = new List<string>();
        var schemasSet = new HashSet<string>(StringComparer.Ordinal);
        var warnings = new List<string>();

        foreach (var snap in snapshots)
        {
            var text = snap.Content;
            var defaultSchemaRaw = FirstCapture(text, @"\.HasDefaultSchema\(\s*""((?:\\.|[^""\\])*)""\s*\)");
            var defaultSchema = defaultSchemaRaw is not null ? UnescapeCSharpString(defaultSchemaRaw) : "public";
            schemasSet.Add(defaultSchema);

            foreach (Match m in HasPostgresEnumRegex().Matches(text))
            {
                var enumSchema = m.Groups[1].Success ? UnescapeCSharpString(m.Groups[1].Value) : defaultSchema;
                var enumName = UnescapeCSharpString(m.Groups[2].Value);
                var vals = ExtractQuotedStrings(m.Groups[3].Value);
                schemasSet.Add(enumSchema);
                allEnums.Add(new EnumDef(enumSchema, enumName, vals));
            }

            var entityBlocks = ExtractEntityBlocks(text);
            var localEntities = new Dictionary<string, EntityDef>(StringComparer.Ordinal);
            var localOrder = new List<string>();

            foreach (var blk in entityBlocks)
            {
                if (!localEntities.TryGetValue(blk.FullName, out var entity))
                {
                    entity = new EntityDef(blk.FullName) { SchemaName = defaultSchema };
                    localEntities[blk.FullName] = entity;
                    localOrder.Add(blk.FullName);
                }

                if (IsRelationshipBlock(blk.Body))
                    ParseRelationshipBlock(blk.Body, blk.VarName, entity, defaultSchema);
                else
                    ParseEntityDefinitionBlock(blk.Body, blk.VarName, entity, defaultSchema);

                if (entity.SchemaName is not null) schemasSet.Add(entity.SchemaName);
            }

            foreach (var fullName in localOrder)
            {
                var ent = localEntities[fullName];
                if (ent.TableName is null)
                {
                    warnings.Add($"Skipped entity without ToTable in {snap.Name}: {fullName}");
                    continue;
                }
                var key = $"{ent.SchemaName ?? defaultSchema}::{fullName}";
                allEntities[key] = ent;
                entityOrder.Add(key);
            }

            foreach (var fullName in localOrder)
            {
                var ent = localEntities[fullName];
                foreach (var fk in ent.ForeignKeys)
                {
                    var principalFull = fk.PrincipalEntity;
                    if (localEntities.TryGetValue(principalFull, out var pEnt))
                        fk.PrincipalEntity = $"{pEnt.SchemaName ?? defaultSchema}::{principalFull}";
                    else
                        fk.PrincipalEntity = $"{defaultSchema}::{principalFull}";
                    fk.DependentEntity = $"{ent.SchemaName ?? defaultSchema}::{fullName}";
                }
            }
        }

        foreach (var key in entityOrder)
        {
            var ent = allEntities[key];
            foreach (var navName in ent.RequiredNavigations)
            {
                if (ent.Columns.TryGetValue($"__json_{navName}", out var col))
                    col.NotNull = true;
            }
        }

        var lines = new List<string>
        {
            "-- Generated by Topograph EF Core Migration Extractor (PostgreSQL)",
            $"-- Snapshots parsed: {string.Join(", ", snapshots.Select(s => s.Name))}",
            ""
        };

        var sortedSchemas = schemasSet.OrderBy(s => s, StringComparer.Ordinal).ToList();
        foreach (var schema in sortedSchemas)
        {
            if (schema == "public") continue;
            lines.Add($"CREATE SCHEMA IF NOT EXISTS {QuoteIdent(schema)};");
        }
        if (sortedSchemas.Any(s => s != "public"))
            lines.Add("");

        foreach (var en in allEnums)
        {
            var qEnum = QualifiedIdent(en.Schema, en.Name);
            var vals = string.Join(", ", en.Values.Select(v => $"'{EscapeSql(v)}'"));
            if (idempotent)
            {
                lines.Add("DO $$ BEGIN");
                lines.Add($"  CREATE TYPE {qEnum} AS ENUM ({vals});");
                lines.Add("EXCEPTION WHEN duplicate_object THEN NULL;");
                lines.Add("END $$;");
            }
            else
            {
                lines.Add($"CREATE TYPE {qEnum} AS ENUM ({vals});");
            }
        }
        if (allEnums.Count > 0) lines.Add("");

        int tableCount = 0;
        var fkStatements = new List<string>();
        var indexStatements = new List<string>();
        var commentStatements = new List<string>();

        foreach (var key in entityOrder)
        {
            var ent = allEntities[key];
            if (ent.TableName is null) continue;
            var schema = ent.SchemaName ?? "public";
            var qTable = QualifiedIdent(schema, ent.TableName);
            tableCount++;

            var bodyLines = new List<string>();
            foreach (var propKey in ent.ColumnOrder)
            {
                if (!ent.Columns.TryGetValue(propKey, out var col) || col.IsSystem) continue;
                var parts = new List<string> { $"  {QuoteIdent(col.ColumnName)} {col.SqlType}" };
                if (col.IsIdentity) parts.Add("GENERATED BY DEFAULT AS IDENTITY");
                if (col.NotNull) parts.Add("NOT NULL");
                if (!string.IsNullOrEmpty(col.DefaultValueSql)) parts.Add($"DEFAULT {col.DefaultValueSql}");
                bodyLines.Add(string.Join(' ', parts));

                if (!string.IsNullOrEmpty(col.Comment))
                    commentStatements.Add($"COMMENT ON COLUMN {qTable}.{QuoteIdent(col.ColumnName)} IS '{EscapeSql(col.Comment)}';");
            }

            if (ent.PrimaryKey is { Properties.Count: > 0 } pk)
            {
                var cols = pk.Properties.Select(p => ResolveColumnName(p, ent)).Select(QuoteIdent).ToList();
                if (cols.Count > 0)
                {
                    var pkName = pk.Name ?? $"pk_{ent.TableName}";
                    bodyLines.Add($"  CONSTRAINT {QuoteIdent(pkName)} PRIMARY KEY ({string.Join(", ", cols)})");
                }
            }

            foreach (var ak in ent.AlternateKeys)
            {
                var cols = ak.Properties.Select(p => ResolveColumnName(p, ent)).Select(QuoteIdent).ToList();
                if (cols.Count > 0)
                {
                    var uqName = ak.Name ?? $"uq_{ent.TableName}_{string.Join("_", cols).Replace("\"", string.Empty, StringComparison.Ordinal)}";
                    bodyLines.Add($"  CONSTRAINT {QuoteIdent(uqName)} UNIQUE ({string.Join(", ", cols)})");
                }
            }

            foreach (var chk in ent.Checks)
                bodyLines.Add($"  CONSTRAINT {QuoteIdent(chk.Name)} CHECK ({chk.Expression})");

            var ifNotExists = idempotent ? "IF NOT EXISTS " : string.Empty;
            lines.Add($"CREATE TABLE {ifNotExists}{qTable} (");
            lines.Add(string.Join(",\n", bodyLines));
            lines.Add(");");
            lines.Add("");

            if (!string.IsNullOrEmpty(ent.Comment))
                commentStatements.Add($"COMMENT ON TABLE {qTable} IS '{EscapeSql(ent.Comment)}';");

            foreach (var idx in ent.Indexes)
            {
                var resolvedCols = idx.Properties.Select(p => ResolveColumnName(p, ent)).ToList();
                if (resolvedCols.Count == 0) continue;
                var colExprs = resolvedCols.Select((cname, pos) =>
                {
                    bool isDesc = pos < idx.DescendingFlags.Count && idx.DescendingFlags[pos];
                    return isDesc ? $"{QuoteIdent(cname)} DESC" : QuoteIdent(cname);
                });
                var uniqueKw = idx.Unique ? "UNIQUE " : string.Empty;
                var idxName = idx.Name ?? $"{(idx.Unique ? "uq" : "ix")}_{ent.TableName}_{string.Join("_", resolvedCols)}";
                var filterClause = !string.IsNullOrEmpty(idx.Filter) ? $" WHERE {idx.Filter}" : string.Empty;
                indexStatements.Add($"CREATE {uniqueKw}INDEX {ifNotExists}{QuoteIdent(idxName)} ON {qTable} ({string.Join(", ", colExprs)}){filterClause};");
            }

            foreach (var fk in ent.ForeignKeys)
            {
                if (!allEntities.TryGetValue(fk.PrincipalEntity, out var principalEnt) || principalEnt.TableName is null)
                    continue;
                var depCols = fk.DependentProperties.Select(p => ResolveColumnName(p, ent)).Select(QuoteIdent).ToList();
                var principalProps = fk.PrincipalProperties ?? principalEnt.PrimaryKey?.Properties ?? [];
                var refCols = principalProps.Select(p => ResolveColumnName(p, principalEnt)).Select(QuoteIdent).ToList();
                if (depCols.Count == 0 || refCols.Count == 0 || depCols.Count != refCols.Count) continue;

                var pSchema = principalEnt.SchemaName ?? "public";
                var qPrincipal = QualifiedIdent(pSchema, principalEnt.TableName);
                var fkName = fk.ConstraintName ?? $"fk_{ent.TableName}_{principalEnt.TableName}_{string.Join("_", fk.DependentProperties).ToLowerInvariant()}";
                var onDeleteClause = fk.OnDelete is not null ? $" ON DELETE {fk.OnDelete}" : string.Empty;

                if (idempotent)
                {
                    fkStatements.Add(
                        $"DO $$ BEGIN\n" +
                        $"  ALTER TABLE {qTable} ADD CONSTRAINT {QuoteIdent(fkName)} FOREIGN KEY ({string.Join(", ", depCols)}) REFERENCES {qPrincipal} ({string.Join(", ", refCols)}){onDeleteClause};\n" +
                        $"EXCEPTION WHEN duplicate_object THEN NULL;\n" +
                        $"END $$;");
                }
                else
                {
                    fkStatements.Add($"ALTER TABLE {qTable} ADD CONSTRAINT {QuoteIdent(fkName)} FOREIGN KEY ({string.Join(", ", depCols)}) REFERENCES {qPrincipal} ({string.Join(", ", refCols)}){onDeleteClause};");
                }
            }
        }

        if (fkStatements.Count > 0)
        {
            lines.Add("-- Foreign Keys");
            lines.AddRange(fkStatements);
            lines.Add("");
        }
        if (indexStatements.Count > 0)
        {
            lines.Add("-- Indexes");
            lines.AddRange(indexStatements);
            lines.Add("");
        }
        if (commentStatements.Count > 0)
        {
            lines.Add("-- Comments");
            lines.AddRange(commentStatements);
            lines.Add("");
        }

        var sql = TripleNewlineRegex().Replace(string.Join('\n', lines), "\n\n").Trim() + "\n";
        return new EfExtractionResult(
            sql,
            sortedSchemas,
            tableCount,
            fkStatements.Count,
            allEnums.Count,
            snapshots.Count,
            warnings);
    }

    private static List<EntityBlock> ExtractEntityBlocks(string text)
    {
        var blocks = new List<EntityBlock>();
        foreach (Match m in EntityHeaderRegex().Matches(text))
        {
            var fullName = UnescapeCSharpString(m.Groups[1].Value);
            var varName = m.Groups[2].Value;
            int braceOpenIdx = m.Index + m.Length - 1;
            int? braceCloseIdx = FindMatchingBrace(text, braceOpenIdx);
            if (!braceCloseIdx.HasValue) continue;
            var body = text.Substring(braceOpenIdx + 1, Math.Max(0, braceCloseIdx.Value - braceOpenIdx - 1));
            blocks.Add(new EntityBlock(fullName, varName, body));
        }
        return blocks;
    }

    private static bool IsRelationshipBlock(string body)
    {
        if (body.Contains(".ToTable(", StringComparison.Ordinal)
            || body.Contains(".Property<", StringComparison.Ordinal)
            || body.Contains(".HasKey(", StringComparison.Ordinal))
        {
            if (!body.Contains(".ToTable(", StringComparison.Ordinal)
                && !body.Contains(".HasKey(", StringComparison.Ordinal)
                && (body.Contains(".HasOne(", StringComparison.Ordinal)
                    || body.Contains(".OwnsOne(", StringComparison.Ordinal)
                    || body.Contains(".OwnsMany(", StringComparison.Ordinal)))
            {
                return true;
            }
            return false;
        }
        return body.Contains(".HasOne(", StringComparison.Ordinal)
            || body.Contains(".OwnsOne(", StringComparison.Ordinal)
            || body.Contains(".Navigation(", StringComparison.Ordinal);
    }

    private static List<string> SplitStatements(string body)
    {
        var stmts = new List<string>();
        var buf = new StringBuilder();
        int braceDepth = 0;
        int parenDepth = 0;
        bool inString = false;
        bool isVerbatim = false;
        int i = 0;
        int len = body.Length;

        while (i < len)
        {
            char ch = body[i];
            if (inString)
            {
                buf.Append(ch);
                if (isVerbatim)
                {
                    if (ch == '"')
                    {
                        if (i + 1 < len && body[i + 1] == '"')
                        {
                            buf.Append(body[i + 1]);
                            i += 2;
                            continue;
                        }
                        inString = false;
                        isVerbatim = false;
                    }
                }
                else
                {
                    if (ch == '\\' && i + 1 < len)
                    {
                        buf.Append(body[i + 1]);
                        i += 2;
                        continue;
                    }
                    if (ch == '"') inString = false;
                }
                i++;
                continue;
            }

            if (ch == '@' && i + 1 < len && body[i + 1] == '"')
            {
                inString = true;
                isVerbatim = true;
                buf.Append(ch).Append(body[i + 1]);
                i += 2;
                continue;
            }
            if (ch == '"')
            {
                inString = true;
                isVerbatim = false;
                buf.Append(ch);
                i++;
                continue;
            }
            if (ch == '{') braceDepth++;
            else if (ch == '}') braceDepth = Math.Max(0, braceDepth - 1);
            else if (ch == '(') parenDepth++;
            else if (ch == ')') parenDepth = Math.Max(0, parenDepth - 1);

            if (ch == ';' && braceDepth == 0 && parenDepth == 0)
            {
                var trimmed = buf.ToString().Trim();
                if (trimmed.Length > 0) stmts.Add(trimmed);
                buf.Clear();
            }
            else
            {
                buf.Append(ch);
            }
            i++;
        }

        var tail = buf.ToString().Trim();
        if (tail.Length > 0) stmts.Add(tail);
        return stmts;
    }

    private static void ParseEntityDefinitionBlock(string body, string varName, EntityDef entity, string defaultSchema)
    {
        var stmts = SplitStatements(body);
        var escVar = Regex.Escape(varName);
        var propRegex = new Regex($@"^{escVar}\.Property<([^>]+)>\(\s*""((?:\\.|[^""\\])*)""\s*\)");

        foreach (var stmt in stmts)
        {
            if (stmt.Contains("UseIdentityByDefaultColumn(", StringComparison.Ordinal))
            {
                var pName = FirstCapture(stmt, @"\.Property<[^>]+>\(\s*""((?:\\.|[^""\\])*)""\s*\)");
                if (pName is not null && entity.Columns.TryGetValue(UnescapeCSharpString(pName), out var col))
                    col.IsIdentity = true;
                continue;
            }
            if (stmt.Contains("UseSerialColumn(", StringComparison.Ordinal))
            {
                var pName = FirstCapture(stmt, @"\.Property<[^>]+>\(\s*""((?:\\.|[^""\\])*)""\s*\)");
                if (pName is not null && entity.Columns.TryGetValue(UnescapeCSharpString(pName), out var col))
                {
                    col.IsSerial = true;
                    col.SqlType = SerialType(col.SqlType);
                }
                continue;
            }

            var pm = propRegex.Match(stmt);
            if (pm.Success)
            {
                var clrType = pm.Groups[1].Value.Trim();
                var propName = UnescapeCSharpString(pm.Groups[2].Value);
                var colNameRaw = FirstCapture(stmt, @"\.HasColumnName\(\s*""((?:\\.|[^""\\])*)""\s*\)");
                var colName = colNameRaw is not null ? UnescapeCSharpString(colNameRaw) : propName;
                var rawTypeCap = FirstCapture(stmt, @"\.HasColumnType\(\s*""((?:\\.|[^""\\])*)""\s*\)");
                var rawType = rawTypeCap is not null ? UnescapeCSharpString(rawTypeCap) : null;
                var maxLenRaw = FirstCapture(stmt, @"\.HasMaxLength\(\s*(\d+)\s*\)");
                int? maxLen = int.TryParse(maxLenRaw, NumberStyles.Integer, CultureInfo.InvariantCulture, out int ml) ? ml : null;
                var sqlType = rawType ?? InferPgType(clrType, maxLen);
                bool isRequired = stmt.Contains(".IsRequired()", StringComparison.Ordinal);
                bool notNull = isRequired || (!clrType.EndsWith('?') && ClrValueTypes.Contains(clrType));
                bool isSys = PgSystemColumns.Contains(colName);

                string? defaultSql = null;
                var dsql = FirstCapture(stmt, @"\.HasDefaultValueSql\(\s*(@?""(?:\\.|""""|[^""\\])*"")\s*\)");
                if (dsql is not null)
                {
                    defaultSql = UnescapeAnyCSharpString(dsql);
                }
                else
                {
                    var dval = FirstCapture(stmt, @"\.HasDefaultValue\(\s*([^)]+)\s*\)");
                    if (dval is not null) defaultSql = FormatEfDefaultLiteral(dval.Trim());
                }

                var commentCap = FirstCapture(stmt, @"\.HasComment\(\s*(@?""(?:\\.|""""|[^""\\])*"")\s*\)");
                entity.UpsertColumn(new ColumnDef
                {
                    PropertyName = propName,
                    ColumnName = colName,
                    SqlType = sqlType,
                    NotNull = notNull,
                    DefaultValueSql = defaultSql,
                    Comment = commentCap is not null ? UnescapeAnyCSharpString(commentCap) : null,
                    IsSystem = isSys
                });
                continue;
            }

            if (stmt.StartsWith($"{varName}.HasKey(", StringComparison.Ordinal))
            {
                var args = FirstParenArgs(stmt, ".HasKey");
                if (args is not null)
                {
                    var props = ExtractQuotedStrings(args);
                    var nameRaw = FirstCapture(stmt, @"\.HasName\(\s*""((?:\\.|[^""\\])*)""\s*\)");
                    entity.PrimaryKey = new KeyDef(nameRaw is not null ? UnescapeCSharpString(nameRaw) : null, props);
                }
                continue;
            }

            if (stmt.StartsWith($"{varName}.HasAlternateKey(", StringComparison.Ordinal))
            {
                var args = FirstParenArgs(stmt, ".HasAlternateKey");
                if (args is not null)
                {
                    var props = ExtractQuotedStrings(args);
                    var nameRaw = FirstCapture(stmt, @"\.HasName\(\s*""((?:\\.|[^""\\])*)""\s*\)");
                    entity.AlternateKeys.Add(new KeyDef(nameRaw is not null ? UnescapeCSharpString(nameRaw) : null, props));
                }
                continue;
            }

            if (stmt.StartsWith($"{varName}.HasIndex(", StringComparison.Ordinal))
            {
                var args = FirstParenArgs(stmt, ".HasIndex");
                if (args is not null)
                {
                    var arr = FirstCapture(args, @"new\[\]\s*\{([^}]*)\}");
                    var props = ExtractQuotedStrings(arr ?? args);
                    var dbNameRaw = FirstCapture(stmt, @"\.HasDatabaseName\(\s*""((?:\\.|[^""\\])*)""\s*\)");
                    bool isUnique = stmt.Contains(".IsUnique()", StringComparison.Ordinal);
                    var filterRaw = FirstCapture(stmt, @"\.HasFilter\(\s*(@?""(?:\\.|""""|[^""\\])*"")\s*\)");
                    var descFlags = new List<bool>();
                    var descArgs = FirstParenArgs(stmt, ".IsDescending");
                    if (descArgs is not null)
                    {
                        var trimmed = descArgs.Trim();
                        if (trimmed.Length == 0)
                            descFlags.AddRange(Enumerable.Repeat(true, props.Count));
                        else
                            descFlags.AddRange(trimmed.Split(',').Select(s => s.Trim() == "true"));
                    }
                    if (props.Count > 0)
                    {
                        entity.Indexes.Add(new IndexDef
                        {
                            Properties = props,
                            Name = dbNameRaw is not null ? UnescapeCSharpString(dbNameRaw) : null,
                            Unique = isUnique,
                            Filter = filterRaw is not null ? UnescapeAnyCSharpString(filterRaw) : null,
                            DescendingFlags = descFlags
                        });
                    }
                }
                continue;
            }

            if (stmt.StartsWith($"{varName}.ToTable(", StringComparison.Ordinal))
            {
                var args = FirstParenArgs(stmt, ".ToTable");
                if (args is not null)
                {
                    var topStrings = ExtractTopLevelStringArgs(args);
                    if (topStrings.Count >= 1) entity.TableName = topStrings[0];
                    if (topStrings.Count >= 2) entity.SchemaName = topStrings[1];
                    else entity.SchemaName ??= defaultSchema;
                }
                var cmtCap = FirstCapture(stmt, @"\.HasComment\(\s*(@?""(?:\\.|""""|[^""\\])*"")\s*\)");
                if (cmtCap is not null) entity.Comment = UnescapeAnyCSharpString(cmtCap);

                foreach (Match cm in CheckConstraintRegex().Matches(stmt))
                {
                    var cName = UnescapeCSharpString(cm.Groups[1].Value);
                    var cExpr = UnescapeAnyCSharpString(cm.Groups[2].Value);
                    entity.Checks.Add(new CheckDef(cName, cExpr));
                }
                continue;
            }

            if (stmt.StartsWith($"{varName}.OwnsOne(", StringComparison.Ordinal)
                || stmt.StartsWith($"{varName}.Navigation(", StringComparison.Ordinal)
                || stmt.StartsWith($"{varName}.HasOne(", StringComparison.Ordinal))
            {
                ParseRelationshipBlock(stmt + ";", varName, entity, defaultSchema);
            }
        }
    }

    private static void ParseRelationshipBlock(string body, string varName, EntityDef entity, string defaultSchema)
    {
        foreach (var stmt in SplitStatements(body))
        {
            if (stmt.StartsWith($"{varName}.OwnsOne(", StringComparison.Ordinal))
            {
                var navName = ExtractSecondQuotedString(stmt, ".OwnsOne");
                if (navName is not null)
                {
                    var jsonColRaw = FirstCapture(stmt, @"\.ToJson\(\s*""((?:\\.|[^""\\])*)""\s*\)");
                    if (jsonColRaw is not null)
                    {
                        var jsonTypeRaw = FirstCapture(stmt, @"\.ToJson\([^)]*\)\s*\.HasColumnType\(\s*""((?:\\.|[^""\\])*)""\s*\)");
                        entity.UpsertColumn(new ColumnDef
                        {
                            PropertyName = $"__json_{navName}",
                            ColumnName = UnescapeCSharpString(jsonColRaw),
                            SqlType = jsonTypeRaw is not null ? UnescapeCSharpString(jsonTypeRaw) : "jsonb",
                            NotNull = false
                        });
                    }
                    else
                    {
                        int braceOpen = stmt.IndexOf('{');
                        if (braceOpen >= 0 && FindMatchingBrace(stmt, braceOpen) is int closeIdx)
                        {
                            var innerBody = stmt.Substring(braceOpen + 1, Math.Max(0, closeIdx - braceOpen - 1));
                            var innerVar = FirstCapture(stmt, @",\s*([A-Za-z_][A-Za-z0-9_]*)\s*=>\s*\{") ?? "b1";
                            var innerTemp = new EntityDef($"{entity.FullName}.{navName}");
                            ParseEntityDefinitionBlock(innerBody, innerVar, innerTemp, defaultSchema);

                            var ownerFkProps = new HashSet<string>(StringComparer.Ordinal);
                            if (innerBody.Contains(".WithOwner(", StringComparison.Ordinal))
                            {
                                var fkArgs = FirstParenArgs(innerBody, ".HasForeignKey");
                                if (fkArgs is not null)
                                {
                                    foreach (var prop in ExtractQuotedStrings(fkArgs))
                                        ownerFkProps.Add(prop);
                                }
                            }

                            var existingColNames = new HashSet<string>(entity.Columns.Values.Select(c => c.ColumnName), StringComparer.Ordinal);
                            foreach (var pKey in innerTemp.ColumnOrder)
                            {
                                if (!innerTemp.Columns.TryGetValue(pKey, out var col) || col.IsSystem) continue;
                                if (ownerFkProps.Contains(col.PropertyName)) continue;
                                if (entity.PrimaryKey?.Properties.Contains(col.PropertyName) == true) continue;
                                var colName = col.ColumnName == col.PropertyName ? $"{navName}_{col.PropertyName}" : col.ColumnName;
                                if (existingColNames.Contains(colName)) continue;
                                entity.UpsertColumn(new ColumnDef
                                {
                                    PropertyName = $"{navName}.{col.PropertyName}",
                                    ColumnName = colName,
                                    SqlType = col.SqlType,
                                    NotNull = col.NotNull,
                                    IsIdentity = col.IsIdentity,
                                    IsSerial = col.IsSerial,
                                    DefaultValueSql = col.DefaultValueSql,
                                    Comment = col.Comment,
                                    IsSystem = col.IsSystem
                                });
                            }
                        }
                    }
                }
                continue;
            }

            if (stmt.StartsWith($"{varName}.Navigation(", StringComparison.Ordinal) && stmt.Contains(".IsRequired()", StringComparison.Ordinal))
            {
                var nav = FirstCapture(stmt, @"\.Navigation\(\s*""((?:\\.|[^""\\])*)""\s*\)");
                if (nav is not null) entity.RequiredNavigations.Add(UnescapeCSharpString(nav));
                continue;
            }

            if (stmt.StartsWith($"{varName}.HasOne(", StringComparison.Ordinal))
            {
                var fkArgs = FirstParenArgs(stmt, ".HasForeignKey");
                if (fkArgs is null) continue;
                var principalRaw = FirstCapture(stmt, @"\.HasOne\(\s*""((?:\\.|[^""\\])*)""\s*");
                if (principalRaw is null) continue;
                var principal = UnescapeCSharpString(principalRaw);

                var depProps = ExtractQuotedStrings(fkArgs);
                if (depProps.Count >= 2 && depProps[0].Contains('.', StringComparison.Ordinal))
                    depProps.RemoveAt(0);

                List<string>? principalProps = null;
                var pkArgs = FirstParenArgs(stmt, ".HasPrincipalKey");
                if (pkArgs is not null)
                {
                    var pp = ExtractQuotedStrings(pkArgs);
                    if (pp.Count >= 2 && pp[0].Contains('.', StringComparison.Ordinal)) pp.RemoveAt(0);
                    if (pp.Count > 0) principalProps = pp;
                }

                var cnameRaw = FirstCapture(stmt, @"\.HasConstraintName\(\s*""((?:\\.|[^""\\])*)""\s*\)");
                var onDelRaw = FirstCapture(stmt, @"\.OnDelete\(\s*DeleteBehavior\.([A-Za-z]+)\s*\)");

                if (depProps.Count > 0)
                {
                    entity.ForeignKeys.Add(new ForeignKeyDef
                    {
                        DependentEntity = entity.FullName,
                        PrincipalEntity = principal,
                        DependentProperties = depProps,
                        PrincipalProperties = principalProps,
                        ConstraintName = cnameRaw is not null ? UnescapeCSharpString(cnameRaw) : null,
                        OnDelete = onDelRaw is not null ? MapDeleteBehavior(onDelRaw) : null
                    });
                }
            }
        }
    }

    private static string ResolveColumnName(string prop, EntityDef entity) =>
        entity.Columns.TryGetValue(prop, out var col) ? col.ColumnName : prop;

    private static string? MapDeleteBehavior(string behavior) => behavior switch
    {
        "Cascade" or "ClientCascade" => "CASCADE",
        "Restrict" => "RESTRICT",
        "SetNull" or "ClientSetNull" => "SET NULL",
        "NoAction" => "NO ACTION",
        _ => null
    };

    private static string SerialType(string type) => type.ToLowerInvariant() switch
    {
        "bigint" or "int8" => "bigserial",
        "smallint" or "int2" => "smallserial",
        _ => "serial"
    };

    private static string InferPgType(string clr, int? maxLength)
    {
        var baseType = clr.EndsWith('?') ? clr[..^1] : clr;
        return baseType switch
        {
            "int" or "System.Int32" => "integer",
            "long" or "System.Int64" => "bigint",
            "short" or "System.Int16" => "smallint",
            "bool" or "System.Boolean" => "boolean",
            "decimal" or "System.Decimal" => "numeric",
            "double" or "System.Double" => "double precision",
            "float" or "System.Single" => "real",
            "Guid" or "System.Guid" => "uuid",
            "DateTime" or "DateTimeOffset" or "System.DateTime" or "System.DateTimeOffset" => "timestamp with time zone",
            "DateOnly" or "System.DateOnly" => "date",
            "TimeOnly" or "System.TimeOnly" => "time",
            "byte[]" => "bytea",
            "string" or "System.String" => maxLength is int len ? $"character varying({len})" : "text",
            _ => "text"
        };
    }

    private static string? FormatEfDefaultLiteral(string raw)
    {
        if (raw is "true" or "false") return raw;
        if (raw.StartsWith('"') && raw.EndsWith('"') && raw.Length >= 2)
            return $"'{EscapeSql(UnescapeCSharpString(raw[1..^1]))}'";
        var stripped = CastPrefixRegex().Replace(raw, string.Empty);
        if (double.TryParse(stripped, NumberStyles.Float, CultureInfo.InvariantCulture, out _))
            return stripped;
        return null;
    }

    private static string QuoteIdent(string name)
    {
        if (SimpleIdentRegex().IsMatch(name) && !PgReservedWords.Contains(name))
            return name;
        return $"\"{name.Replace("\"", "\"\"", StringComparison.Ordinal)}\"";
    }

    private static string QualifiedIdent(string schema, string name) =>
        string.IsNullOrEmpty(schema) ? QuoteIdent(name) : $"{QuoteIdent(schema)}.{QuoteIdent(name)}";

    private static string EscapeSql(string str) => str.Replace("'", "''", StringComparison.Ordinal);

    private static string UnescapeCSharpString(string raw) => raw
        .Replace("\\\"", "\"", StringComparison.Ordinal)
        .Replace("\\\\", "\\", StringComparison.Ordinal)
        .Replace("\\n", "\n", StringComparison.Ordinal)
        .Replace("\\r", string.Empty, StringComparison.Ordinal)
        .Replace("\\t", "\t", StringComparison.Ordinal);

    private static string UnescapeAnyCSharpString(string token)
    {
        var t = token.Trim();
        if (t.StartsWith("@\"", StringComparison.Ordinal) && t.EndsWith('"') && t.Length >= 3)
            return t[2..^1].Replace("\"\"", "\"", StringComparison.Ordinal);
        if (t.StartsWith('"') && t.EndsWith('"') && t.Length >= 2)
            return UnescapeCSharpString(t[1..^1]);
        return t;
    }

    private static string? FirstCapture(string text, string pattern)
    {
        var m = Regex.Match(text, pattern);
        return m.Success && m.Groups.Count >= 2 && m.Groups[1].Success ? m.Groups[1].Value : null;
    }

    private static List<string> ExtractQuotedStrings(string text)
    {
        var result = new List<string>();
        foreach (Match m in QuotedStringRegex().Matches(text))
            result.Add(UnescapeCSharpString(m.Groups[1].Value));
        return result;
    }

    private static List<string> ExtractTopLevelStringArgs(string args)
    {
        var result = new List<string>();
        int i = 0;
        int depth = 0;
        int len = args.Length;
        while (i < len)
        {
            char ch = args[i];
            if (ch is '(' or '{') { depth++; i++; continue; }
            if (ch is ')' or '}') { depth = Math.Max(0, depth - 1); i++; continue; }
            if (ch == '"' && depth == 0)
            {
                i++;
                var sb = new StringBuilder();
                while (i < len)
                {
                    if (args[i] == '\\' && i + 1 < len)
                    {
                        sb.Append(args[i]).Append(args[i + 1]);
                        i += 2;
                        continue;
                    }
                    if (args[i] == '"') { i++; break; }
                    sb.Append(args[i]);
                    i++;
                }
                result.Add(UnescapeCSharpString(sb.ToString()));
                continue;
            }
            i++;
        }
        return result;
    }

    private static string? ExtractSecondQuotedString(string text, string marker)
    {
        var args = FirstParenArgs(text, marker);
        if (args is null) return null;
        var items = ExtractTopLevelStringArgs(args);
        return items.Count >= 2 ? items[1] : null;
    }

    private static string? FirstParenArgs(string text, string marker)
    {
        int markerIdx = text.IndexOf(marker, StringComparison.Ordinal);
        if (markerIdx < 0) return null;
        int openIdx = text.IndexOf('(', markerIdx + marker.Length);
        if (openIdx < 0) return null;

        int depth = 0;
        bool inStr = false;
        for (int i = openIdx; i < text.Length; i++)
        {
            char c = text[i];
            if (inStr)
            {
                if (c == '\\' && i + 1 < text.Length) { i++; continue; }
                if (c == '"') inStr = false;
                continue;
            }
            if (c == '"') inStr = true;
            else if (c == '(') depth++;
            else if (c == ')')
            {
                depth--;
                if (depth == 0)
                    return text.Substring(openIdx + 1, Math.Max(0, i - openIdx - 1));
            }
        }
        return null;
    }

    private static int? FindMatchingBrace(string text, int openIndex)
    {
        int depth = 0;
        bool inStr = false;
        bool isVerbatim = false;
        int i = openIndex;
        int len = text.Length;
        while (i < len)
        {
            char c = text[i];
            if (inStr)
            {
                if (isVerbatim)
                {
                    if (c == '"')
                    {
                        if (i + 1 < len && text[i + 1] == '"') { i += 2; continue; }
                        inStr = false;
                        isVerbatim = false;
                    }
                }
                else
                {
                    if (c == '\\' && i + 1 < len) { i += 2; continue; }
                    if (c == '"') inStr = false;
                }
                i++;
                continue;
            }
            if (c == '@' && i + 1 < len && text[i + 1] == '"')
            {
                inStr = true;
                isVerbatim = true;
                i += 2;
                continue;
            }
            if (c == '"') { inStr = true; isVerbatim = false; }
            else if (c == '{') depth++;
            else if (c == '}')
            {
                depth--;
                if (depth == 0) return i;
            }
            i++;
        }
        return null;
    }

    [GeneratedRegex(@"HasPostgresEnum\(\s*(?:modelBuilder\s*,\s*)?(?:""((?:\\.|[^""\\])*)""\s*,\s*)?""((?:\\.|[^""\\])*)""\s*,\s*new\s*\[\s*\]\s*\{([^}]*)\}\s*\)")]
    private static partial Regex HasPostgresEnumRegex();

    [GeneratedRegex(@"modelBuilder\.Entity\(\s*""((?:\\.|[^""\\])*)""\s*,\s*([A-Za-z_][A-Za-z0-9_]*)\s*=>\s*\{")]
    private static partial Regex EntityHeaderRegex();

    [GeneratedRegex(@"\.HasCheckConstraint\(\s*""((?:\\.|[^""\\])*)""\s*,\s*(@?""(?:\\.|""""|[^""\\])*"")")]
    private static partial Regex CheckConstraintRegex();

    [GeneratedRegex(@"""((?:\\.|[^""\\])*)""")]
    private static partial Regex QuotedStringRegex();

    [GeneratedRegex(@"^\([A-Za-z]+\)\s*")]
    private static partial Regex CastPrefixRegex();

    [GeneratedRegex(@"^[a-z_][a-z0-9_]*$")]
    private static partial Regex SimpleIdentRegex();

    [GeneratedRegex(@"\n\n\n+")]
    private static partial Regex TripleNewlineRegex();
}
