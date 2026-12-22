using System.Text.Json;
using System.Text.RegularExpressions;

namespace Topograph.Core;

public enum SqlSchemaSyntax
{
    Sql,
    Dbml
}

public static class SqlSchemaSyntaxExtensions
{
    public static string RawValue(this SqlSchemaSyntax syntax) => syntax switch
    {
        SqlSchemaSyntax.Dbml => "dbml",
        _ => "sql"
    };

    public static string DisplayName(this SqlSchemaSyntax syntax) => syntax switch
    {
        SqlSchemaSyntax.Dbml => "DBML",
        _ => "SQL DDL"
    };

    public static string FileExtension(this SqlSchemaSyntax syntax) => syntax switch
    {
        SqlSchemaSyntax.Dbml => "dbml",
        _ => "sql"
    };

    public static SqlSchemaSyntax? TryParseRaw(string? raw) => (raw ?? string.Empty).Trim().ToLowerInvariant() switch
    {
        "sql" or "sqlddl" => SqlSchemaSyntax.Sql,
        "dbml" => SqlSchemaSyntax.Dbml,
        _ => null
    };
}

public enum SqlDialect
{
    PostgreSql,
    MySql,
    SqlServer,
    Oracle,
    Sqlite
}

public static class SqlDialectExtensions
{
    public static string RawValue(this SqlDialect dialect) => dialect switch
    {
        SqlDialect.MySql => "mysql",
        SqlDialect.SqlServer => "sqlserver",
        SqlDialect.Oracle => "oracle",
        SqlDialect.Sqlite => "sqlite",
        _ => "postgresql"
    };

    public static string DisplayName(this SqlDialect dialect) => dialect switch
    {
        SqlDialect.MySql => "MySQL",
        SqlDialect.SqlServer => "SQL Server",
        SqlDialect.Oracle => "Oracle",
        SqlDialect.Sqlite => "SQLite",
        _ => "PostgreSQL"
    };

    public static string ShortLabel(this SqlDialect dialect) => dialect switch
    {
        SqlDialect.MySql => "MySQL",
        SqlDialect.SqlServer => "MSSQL",
        SqlDialect.Oracle => "Oracle",
        SqlDialect.Sqlite => "SQLite",
        _ => "PG"
    };

    public static IReadOnlyList<string> CommonTypes(this SqlDialect dialect) => dialect switch
    {
        SqlDialect.MySql => ["CHAR(36)", "BIGINT", "INT", "SMALLINT", "VARCHAR(255)", "TEXT", "DECIMAL(19,4)", "TINYINT(1)", "DATETIME(6)", "TIMESTAMP", "DATE", "JSON", "BLOB"],
        SqlDialect.SqlServer => ["UNIQUEIDENTIFIER", "BIGINT", "INT", "SMALLINT", "NVARCHAR(255)", "NVARCHAR(MAX)", "DECIMAL(19,4)", "BIT", "DATETIMEOFFSET", "DATETIME2", "DATE", "VARBINARY(MAX)"],
        SqlDialect.Oracle => ["RAW(16)", "NUMBER(19)", "NUMBER(10)", "VARCHAR2(255)", "CLOB", "NUMBER(19,4)", "NUMBER(1)", "TIMESTAMP WITH TIME ZONE", "DATE", "BLOB"],
        SqlDialect.Sqlite => ["TEXT", "INTEGER", "REAL", "NUMERIC", "BLOB"],
        _ => ["uuid", "bigint", "integer", "smallint", "varchar(255)", "text", "numeric(19,4)", "boolean", "timestamptz", "timestamp", "date", "jsonb", "bytea"]
    };

    public static SqlDialect? TryParseRaw(string? raw) => (raw ?? string.Empty).Trim().ToLowerInvariant() switch
    {
        "postgresql" or "postgres" or "pg" => SqlDialect.PostgreSql,
        "mysql" => SqlDialect.MySql,
        "sqlserver" or "mssql" or "tsql" => SqlDialect.SqlServer,
        "oracle" => SqlDialect.Oracle,
        "sqlite" => SqlDialect.Sqlite,
        _ => null
    };
}

/// <summary>
/// Format detection, starter templates, and helpers for SQL DDL (.sql / .ddl) and DBML (.dbml) schemas.
/// </summary>
public static partial class SqlDdlSupport
{
    public static readonly HashSet<string> Extensions = new(StringComparer.OrdinalIgnoreCase)
    {
        "sql", "ddl", "dbml"
    };

    public static bool IsSqlDdlContent(string? content)
    {
        var trimmed = (content ?? string.Empty).Trim();
        if (trimmed.Length == 0) return false;
        var sample = trimmed.Length > 8192 ? trimmed[..8192] : trimmed;
        return SqlDdlSignatureRegex().IsMatch(sample) || DbmlSignatureRegex().IsMatch(sample);
    }

    public static SqlSchemaSyntax DetectSyntax(string? filePath, string? content)
    {
        var ext = Path.GetExtension(filePath ?? string.Empty).TrimStart('.').ToLowerInvariant();
        if (ext == "dbml") return SqlSchemaSyntax.Dbml;

        var raw = content ?? string.Empty;
        if (ext is "sql" or "ddl")
        {
            var trimmed = raw.Trim();
            if (trimmed.Length > 0)
            {
                var sample = trimmed.Length > 4096 ? trimmed[..4096] : trimmed;
                if (DbmlSignatureRegex().IsMatch(sample) && !SqlDdlSignatureRegex().IsMatch(sample))
                    return SqlSchemaSyntax.Dbml;
            }
            return SqlSchemaSyntax.Sql;
        }

        var fullSample = raw.Length > 8192 ? raw[..8192] : raw;
        if (DbmlSignatureRegex().IsMatch(fullSample) && !SqlDdlSignatureRegex().IsMatch(fullSample))
            return SqlSchemaSyntax.Dbml;
        return SqlSchemaSyntax.Sql;
    }

    public static SqlDialect DetectDialect(string? content)
    {
        var raw = content ?? string.Empty;
        var metaMatch = LayoutMetaRegex().Match(raw);
        if (metaMatch.Success && metaMatch.Groups.Count >= 2)
        {
            try
            {
                using var doc = JsonDocument.Parse(metaMatch.Groups[1].Value);
                if (doc.RootElement.TryGetProperty("dialect", out var dp) && dp.ValueKind == JsonValueKind.String
                    && SqlDialectExtensions.TryParseRaw(dp.GetString()) is { } parsed)
                {
                    return parsed;
                }
            }
            catch { }
        }

        var lower = (raw.Length > 12_000 ? raw[..12_000] : raw).ToLowerInvariant();
        if (lower.Contains("nvarchar", StringComparison.Ordinal)
            || lower.Contains("uniqueidentifier", StringComparison.Ordinal)
            || lower.Contains("[dbo]", StringComparison.Ordinal)
            || lower.Contains("identity(", StringComparison.Ordinal))
        {
            return SqlDialect.SqlServer;
        }
        if (lower.Contains("varchar2", StringComparison.Ordinal)
            || lower.Contains("number(", StringComparison.Ordinal)
            || lower.Contains("clob", StringComparison.Ordinal))
        {
            return SqlDialect.Oracle;
        }
        if (lower.Contains("auto_increment", StringComparison.Ordinal)
            || lower.Contains("engine=", StringComparison.Ordinal)
            || lower.Contains("tinyint(1)", StringComparison.Ordinal)
            || lower.Contains('`'))
        {
            return SqlDialect.MySql;
        }
        if (lower.Contains("autoincrement", StringComparison.Ordinal))
        {
            return SqlDialect.Sqlite;
        }
        return SqlDialect.PostgreSql;
    }

    public const string BlankSqlDdl = """
        -- Topograph SQL DDL Schema (PostgreSQL)
        CREATE TABLE entities (
          id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
          name varchar(120) NOT NULL,
          created_at timestamptz NOT NULL DEFAULT now()
        );
        """;

    public const string BlankSqlConsole = """
        -- SQL Query Console (Ctrl+Enter: Run Statement | Ctrl+Shift+Enter: Run Script)

        SELECT table_schema, count(*) AS table_count
        FROM information_schema.tables
        WHERE table_schema NOT IN ('pg_catalog', 'information_schema')
        GROUP BY 1
        ORDER BY 1;
        """;

    [GeneratedRegex(@"\bcreate\s+(?:or\s+replace\s+)?(?:unlogged\s+|temp(?:orary)?\s+)?(?:table|type)\b", RegexOptions.IgnoreCase)]
    private static partial Regex DdlObjectRegex();

    public static SqlWorkbenchViewMode DetectRecommendedWorkbenchMode(string? filePath, string content, SqlSchemaSyntax syntax)
    {
        if (syntax == SqlSchemaSyntax.Dbml) return SqlWorkbenchViewMode.ErDiagram;
        var stripped = StripSqlComments(content ?? string.Empty);
        return DdlObjectRegex().IsMatch(stripped)
            ? SqlWorkbenchViewMode.ErDiagram
            : SqlWorkbenchViewMode.Console;
    }

    private static string StripSqlComments(string text)
    {
        var sb = new System.Text.StringBuilder(text.Length);
        int i = 0;
        int len = text.Length;
        bool inLine = false;
        bool inBlock = false;
        bool inSingle = false;

        while (i < len)
        {
            char ch = text[i];
            char next = i + 1 < len ? text[i + 1] : '\0';
            if (inLine)
            {
                if (ch == '\n') { inLine = false; sb.Append(ch); }
                i++;
                continue;
            }
            if (inBlock)
            {
                if (ch == '*' && next == '/') { inBlock = false; i += 2; continue; }
                i++;
                continue;
            }
            if (inSingle)
            {
                sb.Append(ch);
                if (ch == '\'')
                {
                    if (next == '\'') { sb.Append(next); i += 2; continue; }
                    inSingle = false;
                }
                i++;
                continue;
            }
            if (ch == '-' && next == '-') { inLine = true; i += 2; continue; }
            if (ch == '/' && next == '*') { inBlock = true; i += 2; continue; }
            if (ch == '\'') { inSingle = true; sb.Append(ch); i++; continue; }
            sb.Append(ch);
            i++;
        }
        return sb.ToString();
    }

    public const string BlankDbml = """
        // Topograph DBML Schema
        Table entities {
          id uuid [pk, default: `gen_random_uuid()`]
          name varchar(120) [not null]
          created_at timestamptz [not null, default: `now()`]
        }
        """;

    public const string StarterEcommerceSqlDdl = """
        -- E-Commerce Relational Schema (PostgreSQL)
        CREATE TYPE order_status AS ENUM ('DRAFT', 'CONFIRMED', 'PAID', 'SHIPPED', 'CANCELLED');

        CREATE TABLE users (
          id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
          email varchar(255) NOT NULL UNIQUE,
          full_name varchar(120),
          created_at timestamptz NOT NULL DEFAULT now()
        );

        CREATE TABLE accounts (
          id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
          user_id uuid NOT NULL,
          currency char(3) NOT NULL DEFAULT 'USD',
          balance_minor bigint NOT NULL DEFAULT 0,
          created_at timestamptz NOT NULL DEFAULT now(),
          CONSTRAINT fk_accounts_users FOREIGN KEY (user_id) REFERENCES users (id) ON DELETE CASCADE
        );

        CREATE TABLE orders (
          id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
          account_id uuid NOT NULL,
          status order_status NOT NULL DEFAULT 'DRAFT',
          total_minor bigint NOT NULL DEFAULT 0,
          created_at timestamptz NOT NULL DEFAULT now(),
          CONSTRAINT fk_orders_accounts FOREIGN KEY (account_id) REFERENCES accounts (id) ON DELETE RESTRICT
        );

        CREATE TABLE order_items (
          id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
          order_id uuid NOT NULL,
          sku varchar(64) NOT NULL,
          quantity integer NOT NULL DEFAULT 1,
          unit_price_minor bigint NOT NULL,
          CONSTRAINT fk_order_items_orders FOREIGN KEY (order_id) REFERENCES orders (id) ON DELETE CASCADE
        );

        CREATE INDEX idx_accounts_user_id ON accounts (user_id);
        CREATE INDEX idx_orders_account_status ON orders (account_id, status);
        CREATE INDEX idx_order_items_order_id ON order_items (order_id);

        COMMENT ON TABLE orders IS 'Customer checkout orders settled against an account';
        COMMENT ON COLUMN accounts.balance_minor IS 'Available balance stored in minor currency units (cents)';
        """;

    public const string StarterEcommerceDbml = """
        // E-Commerce Relational Schema (DBML)
        Enum order_status {
          DRAFT
          CONFIRMED
          PAID
          SHIPPED
          CANCELLED
        }

        Table users [headercolor: #2563EB] {
          id uuid [pk, default: `gen_random_uuid()`]
          email varchar(255) [not null, unique]
          full_name varchar(120)
          created_at timestamptz [not null, default: `now()`]
        }

        Table accounts [headercolor: #0891B2] {
          id uuid [pk, default: `gen_random_uuid()`]
          user_id uuid [not null, ref: > users.id]
          currency char(3) [not null, default: 'USD']
          balance_minor bigint [not null, default: 0, note: 'Available balance in minor currency units']
          created_at timestamptz [not null, default: `now()`]

          indexes {
            user_id [name: 'idx_accounts_user_id']
          }
        }

        Table orders [headercolor: #059669] {
          id uuid [pk, default: `gen_random_uuid()`]
          account_id uuid [not null]
          status order_status [not null, default: 'DRAFT']
          total_minor bigint [not null, default: 0]
          created_at timestamptz [not null, default: `now()`]

          indexes {
            (account_id, status) [name: 'idx_orders_account_status']
          }
          Note: 'Customer checkout orders settled against an account'
        }

        Table order_items [headercolor: #7C3AED] {
          id uuid [pk, default: `gen_random_uuid()`]
          order_id uuid [not null]
          sku varchar(64) [not null]
          quantity integer [not null, default: 1]
          unit_price_minor bigint [not null]

          indexes {
            order_id [name: 'idx_order_items_order_id']
          }
        }

        Ref fk_orders_accounts: orders.account_id > accounts.id [delete: restrict]
        Ref fk_order_items_orders: order_items.order_id > orders.id [delete: cascade]

        TableGroup Core_Commerce {
          orders
          order_items
        }
        """;

    [GeneratedRegex(@"^\s*(?:create\s+(?:or\s+replace\s+)?(?:unlogged\s+|temp(?:orary)?\s+)?(?:table|type|index|unique\s+index|schema)\b|alter\s+table\b|comment\s+on\s+(?:table|column)\b)", RegexOptions.IgnoreCase | RegexOptions.Multiline)]
    private static partial Regex SqlDdlSignatureRegex();

    [GeneratedRegex(@"^\s*(?:table\s+[A-Za-z0-9_.""`\[\]-]+(?:\s+as\s+[A-Za-z0-9_]+)?(?:\s*\[[^\]]*\])?\s*\{|enum\s+[A-Za-z0-9_.""`\[\]-]+\s*\{|tablegroup\s+[A-Za-z0-9_.""`\[\]-]+(?:\s*\[[^\]]*\])?\s*\{|ref\b[^:\n]*:|project\s+[A-Za-z0-9_.""-]+\s*\{)", RegexOptions.IgnoreCase | RegexOptions.Multiline)]
    private static partial Regex DbmlSignatureRegex();

    [GeneratedRegex(@"(?:--|//)\s*@topograph-layout\s+(\{.*\})")]
    private static partial Regex LayoutMetaRegex();
}

/// <summary>
/// Validates SQL DDL and DBML structural balance (strings, comments, parentheses, braces) with exact 1-based lines.
/// </summary>
public static partial class SqlDdlValidator
{
    public static DiagramSyntaxError? Validate(string? source)
    {
        var raw = source ?? string.Empty;
        if (string.IsNullOrWhiteSpace(raw))
            return new DiagramSyntaxError(1, "SQL / DBML schema document is empty.");

        int count = raw.Length;
        int i = 0;
        int line = 1;
        var stack = new Stack<(char Ch, int Line)>();

        while (i < count)
        {
            char ch = raw[i];
            char next = i + 1 < count ? raw[i + 1] : '\0';

            if (ch == '\n')
            {
                line++;
                i++;
                continue;
            }

            // Line comments: -- or //
            if ((ch == '-' && next == '-') || (ch == '/' && next == '/'))
            {
                i += 2;
                while (i < count && raw[i] != '\n') i++;
                continue;
            }

            // Block comments: /* ... */
            if (ch == '/' && next == '*')
            {
                int startLine = line;
                i += 2;
                bool closed = false;
                while (i < count)
                {
                    if (raw[i] == '\n') line++;
                    if (raw[i] == '*' && i + 1 < count && raw[i + 1] == '/')
                    {
                        i += 2;
                        closed = true;
                        break;
                    }
                    i++;
                }
                if (!closed)
                    return new DiagramSyntaxError(startLine, "Unclosed block comment /* ... */.");
                continue;
            }

            // Triple-quoted DBML strings: ''' ... '''
            if (ch == '\'' && i + 2 < count && raw[i + 1] == '\'' && raw[i + 2] == '\'')
            {
                int startLine = line;
                i += 3;
                bool closed = false;
                while (i + 2 < count)
                {
                    if (raw[i] == '\n') line++;
                    if (raw[i] == '\'' && raw[i + 1] == '\'' && raw[i + 2] == '\'')
                    {
                        i += 3;
                        closed = true;
                        break;
                    }
                    i++;
                }
                if (!closed)
                    return new DiagramSyntaxError(startLine, "Unclosed multi-line string literal '''.");
                continue;
            }

            // Single-quoted string literal
            if (ch == '\'')
            {
                int startLine = line;
                i++;
                bool closed = false;
                while (i < count)
                {
                    if (raw[i] == '\n') line++;
                    if (raw[i] == '\\' && i + 1 < count)
                    {
                        i += 2;
                        continue;
                    }
                    if (raw[i] == '\'')
                    {
                        if (i + 1 < count && raw[i + 1] == '\'')
                        {
                            i += 2;
                            continue;
                        }
                        i++;
                        closed = true;
                        break;
                    }
                    i++;
                }
                if (!closed)
                    return new DiagramSyntaxError(startLine, "Unclosed single-quoted string literal.");
                continue;
            }

            // Double-quoted identifier
            if (ch == '"')
            {
                int startLine = line;
                i++;
                bool closed = false;
                while (i < count)
                {
                    if (raw[i] == '\n')
                        return new DiagramSyntaxError(startLine, "Unclosed double-quoted identifier.");
                    if (raw[i] == '"')
                    {
                        if (i + 1 < count && raw[i + 1] == '"')
                        {
                            i += 2;
                            continue;
                        }
                        i++;
                        closed = true;
                        break;
                    }
                    i++;
                }
                if (!closed)
                    return new DiagramSyntaxError(startLine, "Unclosed double-quoted identifier.");
                continue;
            }

            // Backtick-quoted identifier or DBML expression
            if (ch == '`')
            {
                int startLine = line;
                i++;
                bool closed = false;
                while (i < count)
                {
                    if (raw[i] == '\n') line++;
                    if (raw[i] == '`')
                    {
                        i++;
                        closed = true;
                        break;
                    }
                    i++;
                }
                if (!closed)
                    return new DiagramSyntaxError(startLine, "Unclosed backtick expression.");
                continue;
            }

            // PostgreSQL dollar-quoted blocks: $$ ... $$ or $tag$ ... $tag$
            if (ch == '$')
            {
                int tagEnd = i + 1;
                while (tagEnd < count)
                {
                    char tc = raw[tagEnd];
                    if (tc == '$') break;
                    if (!(char.IsAsciiLetterOrDigit(tc) || tc == '_'))
                    {
                        tagEnd = -1;
                        break;
                    }
                    tagEnd++;
                }
                if (tagEnd >= i + 1 && tagEnd < count && raw[tagEnd] == '$')
                {
                    var tag = raw.Substring(i, tagEnd - i + 1);
                    int startLine = line;
                    i = tagEnd + 1;
                    bool closed = false;
                    while (i <= count - tag.Length)
                    {
                        if (raw[i] == '\n') line++;
                        if (raw[i] == '$' && string.CompareOrdinal(raw, i, tag, 0, tag.Length) == 0)
                        {
                            i += tag.Length;
                            closed = true;
                            break;
                        }
                        i++;
                    }
                    if (!closed)
                        return new DiagramSyntaxError(startLine, $"Unclosed dollar-quoted block {tag}.");
                    continue;
                }
            }

            if (ch is '(' or '{' or '[')
            {
                stack.Push((ch, line));
            }
            else if (ch is ')' or '}' or ']')
            {
                char expected = ch switch { ')' => '(', '}' => '{', _ => '[' };
                if (stack.Count == 0)
                    return new DiagramSyntaxError(line, $"Unexpected closing '{ch}' without matching '{expected}'.");
                var top = stack.Pop();
                if (top.Ch != expected)
                    return new DiagramSyntaxError(line, $"Mismatched '{ch}' (expected closing for '{top.Ch}' opened at line {top.Line}).");
            }

            i++;
        }

        if (stack.Count > 0)
        {
            var unclosed = stack.Peek();
            return new DiagramSyntaxError(unclosed.Line, $"Unclosed '{unclosed.Ch}' opened at line {unclosed.Line}.");
        }

        return null;
    }

    public static (SqlSchemaSyntax Syntax, int TableCount, int RelationCount) QuickSummary(string source, string? filePath = null)
    {
        var raw = source ?? string.Empty;
        var syntax = SqlDdlSupport.DetectSyntax(filePath, raw);
        if (syntax == SqlSchemaSyntax.Dbml)
        {
            return (SqlSchemaSyntax.Dbml, DbmlTableRegex().Matches(raw).Count, DbmlRefRegex().Matches(raw).Count);
        }
        return (SqlSchemaSyntax.Sql, SqlTableRegex().Matches(raw).Count, SqlRefRegex().Matches(raw).Count);
    }

    [GeneratedRegex(@"\bcreate\s+(?:or\s+replace\s+)?(?:unlogged\s+|temp(?:orary)?\s+)?table\s+(?:if\s+not\s+exists\s+)?([A-Za-z0-9_.""`\[\]-]+)", RegexOptions.IgnoreCase | RegexOptions.Multiline)]
    private static partial Regex SqlTableRegex();

    [GeneratedRegex(@"\breferences\s+([A-Za-z0-9_.""`\[\]-]+)", RegexOptions.IgnoreCase | RegexOptions.Multiline)]
    private static partial Regex SqlRefRegex();

    [GeneratedRegex(@"^\s*table\s+([A-Za-z0-9_.""`\[\]-]+)", RegexOptions.IgnoreCase | RegexOptions.Multiline)]
    private static partial Regex DbmlTableRegex();

    [GeneratedRegex(@"(?:^\s*ref\b[^:\n]*:|\bref\s*:)", RegexOptions.IgnoreCase | RegexOptions.Multiline)]
    private static partial Regex DbmlRefRegex();
}

/// <summary>
/// Regex-based syntax highlighter for SQL DDL & DBML reusing Topograph's HighlightToken / PlantUmlTokenKind.
/// </summary>
public static partial class SqlDdlSyntaxHighlighter
{
    public static List<HighlightToken> Tokenize(string text) => RegexTokenCollector.Collect(text,
    [
        (LayoutPragmaRegex(), PlantUmlTokenKind.Preprocessor),
        (BlockCommentRegex(), PlantUmlTokenKind.Comment),
        (LineCommentRegex(), PlantUmlTokenKind.Comment),
        (TripleStringRegex(), PlantUmlTokenKind.String),
        (SingleStringRegex(), PlantUmlTokenKind.String),
        (BacktickExprRegex(), PlantUmlTokenKind.Skinparam),
        (HexColorRegex(), PlantUmlTokenKind.ColorHex),
        (DirectiveRegex(), PlantUmlTokenKind.Directive),
        (TypeRegex(), PlantUmlTokenKind.TypeKeyword),
        (KeywordRegex(), PlantUmlTokenKind.Keyword),
        (DbmlOpRegex(), PlantUmlTokenKind.Arrow),
        (NumberRegex(), PlantUmlTokenKind.ColorHex)
    ]);

    [GeneratedRegex(@"(?:--|//)\s*@topograph-layout\b.*$", RegexOptions.Multiline)]
    private static partial Regex LayoutPragmaRegex();

    [GeneratedRegex(@"/\*[\s\S]*?\*/")]
    private static partial Regex BlockCommentRegex();

    [GeneratedRegex(@"(?:--|//).*$", RegexOptions.Multiline)]
    private static partial Regex LineCommentRegex();

    [GeneratedRegex(@"'''[\s\S]*?'''")]
    private static partial Regex TripleStringRegex();

    [GeneratedRegex(@"'(?:''|\\.|[^'\\\n])*'")]
    private static partial Regex SingleStringRegex();

    [GeneratedRegex(@"`[^`\n]*`")]
    private static partial Regex BacktickExprRegex();

    [GeneratedRegex(@"#[0-9A-Fa-f]{6}\b|#[0-9A-Fa-f]{3}\b")]
    private static partial Regex HexColorRegex();

    [GeneratedRegex(@"\b(?:CREATE|ALTER|DROP|TABLE|VIEW|INDEX|TYPE|SCHEMA|ENUM|CONSTRAINT|PRIMARY|FOREIGN|REFERENCES|UNIQUE|COMMENT|Table|Enum|Ref|TableGroup|Project|Indexes|Note)\b", RegexOptions.IgnoreCase)]
    private static partial Regex DirectiveRegex();

    [GeneratedRegex(@"\b(?:ADD|COLUMN|KEY|NOT|NULL|DEFAULT|CHECK|ON|DELETE|UPDATE|CASCADE|SET|RESTRICT|NO|ACTION|IF|EXISTS|AS|IS|USING|WHERE|GENERATED|ALWAYS|BY|IDENTITY|AUTO_INCREMENT|AUTOINCREMENT|UNSIGNED|IN|AND|OR|WITH|TIME|ZONE|headercolor|pk|increment|not null|note|ref|name|type|delete|update)\b", RegexOptions.IgnoreCase)]
    private static partial Regex KeywordRegex();

    [GeneratedRegex(@"\b(?:uuid|bigint|bigserial|serial|smallserial|integer|int|int2|int4|int8|smallint|tinyint|mediumint|varchar|varchar2|nvarchar|nvarchar2|char|nchar|character\s+varying|text|clob|nclob|numeric|decimal|number|money|float|double|real|boolean|bool|bit|date|time|timestamp|timestamptz|datetime|datetime2|datetimeoffset|json|jsonb|bytea|blob|raw|varbinary|uniqueidentifier|inet|cidr|macaddr|xml)\b", RegexOptions.IgnoreCase)]
    private static partial Regex TypeRegex();

    [GeneratedRegex(@"(?:<>|->|<->|(?<=\s)[<>-](?=\s))")]
    private static partial Regex DbmlOpRegex();

    [GeneratedRegex(@"\b\d+(?:\.\d+)?\b")]
    private static partial Regex NumberRegex();
}

/// <summary>
/// Active SQL workbench layout mode (Console query runner vs ER diagram vs Split).
/// </summary>
public enum SqlWorkbenchViewMode
{
    Console,
    ErDiagram,
    Split
}

/// <summary>
/// Context-aware autocomplete engine for SQL DDL & DBML code editing.
/// </summary>
public static partial class SqlDdlAutocompleteEngine
{
    private static readonly (string Label, string Detail)[] SqlTypes =
    [
        ("uuid", "128-bit UUID identifier"),
        ("bigint", "64-bit signed integer"),
        ("integer", "32-bit signed integer"),
        ("smallint", "16-bit signed integer"),
        ("varchar(255)", "Variable-length string"),
        ("varchar(64)", "Short variable-length string"),
        ("char(3)", "Fixed-length code (e.g. ISO currency)"),
        ("text", "Unlimited text column"),
        ("numeric(19,4)", "Exact decimal for financial values"),
        ("boolean", "True / false flag"),
        ("timestamptz", "Timestamp with time zone (PostgreSQL)"),
        ("timestamp", "Timestamp without time zone"),
        ("date", "Calendar date"),
        ("jsonb", "Binary JSON document (PostgreSQL)"),
        ("json", "JSON document"),
        ("bytea", "Binary byte array"),
        ("nvarchar(255)", "Unicode string (SQL Server)"),
        ("uniqueidentifier", "UUID identifier (SQL Server)"),
        ("varchar2(255)", "Variable string (Oracle)"),
        ("number(19,4)", "Decimal number (Oracle)")
    ];

    private static readonly (string Label, string Detail)[] SqlClauses =
    [
        ("PRIMARY KEY", "Column or table primary key"),
        ("NOT NULL", "Disallow NULL values"),
        ("UNIQUE", "Enforce unique values"),
        ("DEFAULT now()", "Default current timestamp"),
        ("DEFAULT gen_random_uuid()", "Default random UUID (PostgreSQL)"),
        ("DEFAULT 0", "Default numeric zero"),
        ("DEFAULT false", "Default boolean false"),
        ("REFERENCES ", "Foreign key target table(column)"),
        ("ON DELETE CASCADE", "Delete child rows when parent is deleted"),
        ("ON DELETE RESTRICT", "Block parent deletion while children exist"),
        ("ON DELETE SET NULL", "Nullify FK when parent is deleted"),
        ("ON UPDATE CASCADE", "Propagate parent key updates"),
        ("SELECT ", "Query rows from tables"),
        ("FROM ", "Source table or subquery"),
        ("WHERE ", "Filter rows"),
        ("JOIN ", "Join another table"),
        ("LEFT JOIN ", "Left outer join"),
        ("INNER JOIN ", "Inner join"),
        ("GROUP BY ", "Aggregate rows by columns"),
        ("ORDER BY ", "Sort result rows"),
        ("HAVING ", "Filter aggregated groups"),
        ("LIMIT ", "Limit returned rows"),
        ("OFFSET ", "Skip leading rows"),
        ("DISTINCT ", "Remove duplicate rows"),
        ("WITH ", "Common table expression (CTE)"),
        ("EXPLAIN ANALYZE ", "Show live query execution plan"),
        ("COUNT(*)", "Count rows"),
        ("ILIKE ", "Case-insensitive pattern match"),
        ("IS NULL", "Match NULL values"),
        ("IS NOT NULL", "Match non-NULL values"),
        ("INSERT INTO ", "Insert rows into table"),
        ("UPDATE ", "Update table rows"),
        ("DELETE FROM ", "Delete table rows"),
        ("RETURNING *", "Return affected rows"),
        ("CONSTRAINT fk_", "Named foreign key constraint"),
        ("CHECK ()", "Row check constraint"),
        ("GENERATED BY DEFAULT AS IDENTITY", "Auto-incrementing SQL identity column")
    ];

    private static readonly (string Label, string InsertText, string Detail)[] SqlSnippets =
    [
        ("CREATE TABLE", "CREATE TABLE new_table (\n  id uuid PRIMARY KEY DEFAULT gen_random_uuid(),\n  name varchar(120) NOT NULL,\n  created_at timestamptz NOT NULL DEFAULT now()\n);", "Table with UUID PK & created_at"),
        ("ALTER TABLE ADD FK", "ALTER TABLE child_table\n  ADD CONSTRAINT fk_child_parent FOREIGN KEY (parent_id) REFERENCES parent_table (id) ON DELETE CASCADE;", "Named Foreign Key constraint"),
        ("CREATE INDEX", "CREATE INDEX idx_table_col ON table_name (column_name);", "B-tree index"),
        ("CREATE UNIQUE INDEX", "CREATE UNIQUE INDEX uq_table_col ON table_name (column_name);", "Unique index"),
        ("CREATE TYPE ENUM", "CREATE TYPE status_enum AS ENUM ('DRAFT', 'ACTIVE', 'ARCHIVED');", "PostgreSQL Enum type"),
        ("COMMENT ON COLUMN", "COMMENT ON COLUMN table_name.column_name IS 'Description';", "Column documentation comment")
    ];

    private static readonly (string Label, string InsertText, string Detail)[] DbmlSnippets =
    [
        ("Table", "Table new_table {\n  id uuid [pk, default: `gen_random_uuid()`]\n  name varchar(120) [not null]\n  created_at timestamptz [not null, default: `now()`]\n}", "DBML Table block"),
        ("Ref", "Ref fk_child_parent: child.parent_id > parent.id [delete: cascade]", "DBML Foreign Key relationship"),
        ("Enum", "Enum status_enum {\n  DRAFT\n  ACTIVE\n  ARCHIVED\n}", "DBML Enum block"),
        ("TableGroup", "TableGroup Domain_Group {\n  table_a\n  table_b\n}", "DBML visual table group"),
        ("indexes", "indexes {\n  (col_a, col_b) [name: 'idx_name']\n}", "DBML table indexes block")
    ];

    private static readonly HashSet<string> NonAliasKeywords = new(StringComparer.OrdinalIgnoreCase)
    {
        "where", "join", "left", "right", "inner", "outer", "full", "cross",
        "on", "group", "order", "having", "limit", "offset", "set", "values", "union", "select"
    };

    public static (int ReplaceStart, int ReplaceLength, List<CompletionItem> Items) Complete(
        string text,
        int cursorOffset,
        bool forceTrigger = false,
        PgDatabaseCatalog? liveCatalog = null)
    {
        var raw = text ?? string.Empty;
        int clamped = Math.Clamp(cursorOffset, 0, raw.Length);
        int lineStart = clamped > 0 ? raw.LastIndexOf('\n', clamped - 1) + 1 : 0;
        var lineUpToCursor = raw[lineStart..clamped];

        int tokenStart = lineUpToCursor.Length;
        while (tokenStart > 0)
        {
            char c = lineUpToCursor[tokenStart - 1];
            if (char.IsLetterOrDigit(c) || c == '_' || c == '.')
                tokenStart--;
            else
                break;
        }

        int replaceStart = lineStart + tokenStart;
        int replaceLen = clamped - replaceStart;
        var prefix = lineUpToCursor[tokenStart..];
        var trimmedBefore = lineUpToCursor.Trim().ToLowerInvariant();

        // Live catalog dot-completion: schema.table or table/alias.column
        if (liveCatalog is not null && prefix.LastIndexOf('.') is int dotIdx && dotIdx >= 0)
        {
            var lhs = prefix[..dotIdx].ToLowerInvariant();
            var rhs = prefix[(dotIdx + 1)..];
            int rhsStart = replaceStart + lhs.Length + 1;
            int rhsLen = Math.Max(0, replaceLen - (lhs.Length + 1));

            var schemaNode = liveCatalog.Schemas.FirstOrDefault(s => string.Equals(s.Name, lhs, StringComparison.OrdinalIgnoreCase));
            if (schemaNode is not null)
            {
                var items = schemaNode.Tables.Select(tbl =>
                    new CompletionItem(tbl.Name, tbl.Name, CompletionCategory.Symbol, $"{schemaNode.Name}.{tbl.Name} ({tbl.Columns.Count} cols)"))
                    .ToList();
                var rankedTables = FilterAndRank(items, rhs);
                if (rankedTables.Count > 0) return (rhsStart, rhsLen, rankedTables.Take(30).ToList());
            }

            var aliasMap = ExtractQueryTableAliases(raw, liveCatalog);
            if (!aliasMap.TryGetValue(lhs, out var targetTable))
            {
                targetTable = liveCatalog.AllTables.FirstOrDefault(t =>
                    string.Equals(t.Name, lhs, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(t.DisplayQualifiedName, lhs, StringComparison.OrdinalIgnoreCase));
            }
            if (targetTable is not null)
            {
                var items = targetTable.Columns.Select(col =>
                {
                    var flags = new List<string> { col.DataType };
                    if (col.IsPrimaryKey) flags.Add("PK");
                    if (col.ForeignKeyTarget is not null) flags.Add($"FK -> {col.ForeignKeyTarget}");
                    if (!col.IsNullable) flags.Add("NOT NULL");
                    return new CompletionItem(col.Name, col.Name, CompletionCategory.Symbol, string.Join(" • ", flags));
                }).ToList();
                var rankedCols = FilterAndRank(items, rhs);
                if (rankedCols.Count > 0) return (rhsStart, rhsLen, rankedCols.Take(30).ToList());
            }
        }

        bool isDbml = SqlDdlSupport.DetectSyntax(null, raw) == SqlSchemaSyntax.Dbml;
        var declaredTables = ExtractDeclaredNames(TableExtractRegex(), raw);
        var declaredEnums = ExtractDeclaredNames(EnumExtractRegex(), raw);

        // Live catalog table suggestions after FROM / JOIN / INTO / UPDATE / TABLE
        if (liveCatalog is not null
            && (trimmedBefore.EndsWith("from", StringComparison.Ordinal)
                || trimmedBefore.Contains("from ", StringComparison.Ordinal)
                || trimmedBefore.Contains("join ", StringComparison.Ordinal)
                || trimmedBefore.Contains("into ", StringComparison.Ordinal)
                || trimmedBefore.StartsWith("update ", StringComparison.Ordinal)
                || trimmedBefore.EndsWith("table", StringComparison.Ordinal)))
        {
            var words = trimmedBefore.Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries);
            var lastWord = words.Length > 0 ? words[^1] : string.Empty;
            bool tableContext = lastWord is "from" or "join" or "into" or "update" or "table" || prefix.Length >= 1;
            if (tableContext && !trimmedBefore.Contains("where ", StringComparison.Ordinal) && !trimmedBefore.Contains(" on ", StringComparison.Ordinal))
            {
                var tableItems = new List<CompletionItem>();
                foreach (var schema in liveCatalog.Schemas)
                {
                    tableItems.Add(new CompletionItem($"{schema.Name}.", $"{schema.Name}.", CompletionCategory.Symbol, $"Schema ({schema.Tables.Count} tables)"));
                    foreach (var tbl in schema.Tables)
                    {
                        tableItems.Add(new CompletionItem(tbl.DisplayQualifiedName, tbl.DisplayQualifiedName, CompletionCategory.Symbol, $"{tbl.TableType} • {tbl.Columns.Count} cols"));
                    }
                }
                var rankedLive = FilterAndRank(tableItems, prefix);
                if (rankedLive.Count > 0 && (forceTrigger || prefix.Length > 0 || lastWord is "from" or "join" or "into" or "update"))
                    return (replaceStart, replaceLen, rankedLive.Take(30).ToList());
            }
        }

        if (trimmedBefore.Contains("references ", StringComparison.Ordinal)
            || trimmedBefore.Contains("ref:", StringComparison.Ordinal)
            || trimmedBefore.StartsWith("ref ", StringComparison.Ordinal))
        {
            var refItems = new List<CompletionItem>();
            foreach (var tbl in declaredTables)
            {
                var target = isDbml ? $"{tbl}.id" : $"{tbl} (id)";
                refItems.Add(new CompletionItem(target, target, CompletionCategory.Symbol, $"Reference {tbl} primary key"));
            }
            var rankedRef = FilterAndRank(refItems, prefix);
            if (rankedRef.Count > 0) return (replaceStart, replaceLen, rankedRef);
        }

        if (!forceTrigger && prefix.Length < 2)
            return (clamped, 0, []);

        var pool = new List<CompletionItem>();
        if (liveCatalog is not null)
        {
            var referencedIds = new HashSet<string>(ExtractQueryTableAliases(raw, liveCatalog).Values.Select(t => t.Id), StringComparer.Ordinal);
            foreach (var tbl in liveCatalog.AllTables.Where(t => referencedIds.Contains(t.Id)))
            {
                foreach (var col in tbl.Columns)
                    pool.Add(new CompletionItem(col.Name, col.Name, CompletionCategory.Symbol, $"{tbl.Name}.{col.Name} • {col.DataType}"));
            }
            foreach (var tbl in liveCatalog.AllTables)
                pool.Add(new CompletionItem(tbl.DisplayQualifiedName, tbl.DisplayQualifiedName, CompletionCategory.Symbol, $"Live PG table ({tbl.Columns.Count} cols)"));
        }
        foreach (var tbl in declaredTables)
        {
            if (!string.Equals(tbl, prefix, StringComparison.OrdinalIgnoreCase))
                pool.Add(new CompletionItem(tbl, tbl, CompletionCategory.Symbol, "Declared table"));
        }
        foreach (var en in declaredEnums)
        {
            if (!string.Equals(en, prefix, StringComparison.OrdinalIgnoreCase))
                pool.Add(new CompletionItem(en, en, CompletionCategory.Symbol, "Declared enum type"));
        }
        foreach (var (ty, detail) in SqlTypes)
        {
            pool.Add(new CompletionItem(ty, ty, CompletionCategory.Keyword, detail));
        }
        if (isDbml)
        {
            foreach (var (label, insertText, detail) in DbmlSnippets)
                pool.Add(new CompletionItem(label, insertText, CompletionCategory.Snippet, detail));
            foreach (var (kw, detail) in new (string, string)[]
            {
                ("pk", "Primary key"),
                ("not null", "Disallow NULL"),
                ("unique", "Unique constraint"),
                ("increment", "Auto increment"),
                ("default: ", "Default value"),
                ("note: ''", "Column note"),
                ("ref: > ", "Inline foreign key reference")
            })
            {
                pool.Add(new CompletionItem(kw, kw, CompletionCategory.Directive, detail));
            }
        }
        else
        {
            foreach (var (clause, detail) in SqlClauses)
                pool.Add(new CompletionItem(clause, clause, CompletionCategory.Directive, detail));
            foreach (var (label, insertText, detail) in SqlSnippets)
                pool.Add(new CompletionItem(label, insertText, CompletionCategory.Snippet, detail));
        }

        var ranked = FilterAndRank(pool, prefix);
        return (replaceStart, replaceLen, ranked.Take(20).ToList());
    }

    private static Dictionary<string, PgTableNode> ExtractQueryTableAliases(string text, PgDatabaseCatalog catalog)
    {
        var result = new Dictionary<string, PgTableNode>(StringComparer.OrdinalIgnoreCase);
        var allTables = catalog.AllTables.ToList();
        foreach (Match match in TableRefAliasRegex().Matches(text))
        {
            if (!match.Success) continue;
            var rawTable = match.Groups[1].Value.Replace("\"", string.Empty, StringComparison.Ordinal).ToLowerInvariant();
            var resolved = rawTable.Contains('.', StringComparison.Ordinal)
                ? allTables.FirstOrDefault(t => string.Equals(t.DisplayQualifiedName, rawTable, StringComparison.OrdinalIgnoreCase))
                : allTables.FirstOrDefault(t => string.Equals(t.Name, rawTable, StringComparison.OrdinalIgnoreCase));
            if (resolved is null) continue;
            result[resolved.Name] = resolved;
            result[resolved.DisplayQualifiedName] = resolved;
            if (match.Groups[2].Success)
            {
                var alias = match.Groups[2].Value;
                if (!NonAliasKeywords.Contains(alias))
                    result[alias] = resolved;
            }
        }
        return result;
    }

    private static List<string> ExtractDeclaredNames(Regex regex, string text)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var result = new List<string>();
        foreach (Match m in regex.Matches(text))
        {
            if (!m.Success || m.Groups.Count < 2) continue;
            var raw = m.Groups[1].Value
                .Replace("\"", string.Empty, StringComparison.Ordinal)
                .Replace("`", string.Empty, StringComparison.Ordinal)
                .Replace("[", string.Empty, StringComparison.Ordinal)
                .Replace("]", string.Empty, StringComparison.Ordinal);
            if (raw.Length > 0 && seen.Add(raw))
                result.Add(raw);
        }
        return result;
    }

    private static List<CompletionItem> FilterAndRank(List<CompletionItem> items, string prefix)
    {
        var clean = prefix.Trim().ToLowerInvariant();
        if (clean.Length == 0) return items;
        var starts = items.Where(i => i.Label.StartsWith(clean, StringComparison.OrdinalIgnoreCase));
        var contains = items.Where(i => !i.Label.StartsWith(clean, StringComparison.OrdinalIgnoreCase) && i.Label.Contains(clean, StringComparison.OrdinalIgnoreCase));
        return [.. starts, .. contains];
    }

    [GeneratedRegex(@"(?:create\s+(?:or\s+replace\s+)?(?:unlogged\s+|temp(?:orary)?\s+)?table\s+(?:if\s+not\s+exists\s+)?|^\s*table\s+)([A-Za-z0-9_.""`\[\]-]+)", RegexOptions.IgnoreCase | RegexOptions.Multiline)]
    private static partial Regex TableExtractRegex();

    [GeneratedRegex(@"(?:create\s+type\s+|^\s*enum\s+)([A-Za-z0-9_.""`\[\]-]+)", RegexOptions.IgnoreCase | RegexOptions.Multiline)]
    private static partial Regex EnumExtractRegex();

    [GeneratedRegex(@"\b(?:from|join|update|into)\s+([A-Za-z0-9_.""]+)(?:\s+(?:as\s+)?([A-Za-z_][A-Za-z0-9_]*))?", RegexOptions.IgnoreCase)]
    private static partial Regex TableRefAliasRegex();
}
