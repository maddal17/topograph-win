using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Topograph.Core;

public sealed class PgDockerConfig
{
    public string ContainerName { get; set; } = "pg-sandbox-db";
    public int Port { get; set; } = 5439;
    public string User { get; set; } = "postgres";
    public string Password { get; set; } = "postgres";
    public string Database { get; set; } = "sandbox";
    public string SandboxDirectory { get; set; } = DefaultSandboxDirectory();

    public string ExpandedSandboxPath => ExpandPath(SandboxDirectory);

    public PgDockerConfig Clone() => new()
    {
        ContainerName = ContainerName,
        Port = Port,
        User = User,
        Password = Password,
        Database = Database,
        SandboxDirectory = SandboxDirectory
    };

    public static string DefaultSandboxDirectory() =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "topograph-pg-sandbox");

    internal static string ExpandPath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return DefaultSandboxDirectory();
        var expanded = Environment.ExpandEnvironmentVariables(path.Trim());
        if (expanded.StartsWith('~'))
        {
            var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            expanded = expanded.Length == 1 ? home : Path.Combine(home, expanded[1..].TrimStart('/', '\\'));
        }
        try { return Path.GetFullPath(expanded); }
        catch { return expanded; }
    }
}

public sealed class PgLocalMigrationProfile
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = string.Empty;
    public string SourcePath { get; set; } = string.Empty;
    public string Database { get; set; } = string.Empty;
    public string Kind { get; set; } = "ef-snapshot"; // "ef-snapshot" | "sql-dir"

    public string ExpandedSourcePath => PgDockerConfig.ExpandPath(SourcePath);
}

public sealed record PgDockerStatus(
    bool DockerInstalled,
    bool DaemonRunning,
    bool ContainerRunning,
    List<string> Databases,
    string Message)
{
    public static PgDockerStatus Unknown { get; } = new(false, false, false, [], "Not checked yet");
}

public sealed record PgQueryResult(
    bool Succeeded,
    List<string> Columns,
    List<List<string>> Rows,
    List<string> Notices,
    string? ErrorMessage = null,
    int? ErrorLine = null,
    int DurationMs = 0,
    int RowCount = 0,
    string Database = "");

public sealed record PgColumnNode(
    string Id,
    string Name,
    string DataType,
    bool IsNullable,
    bool IsPrimaryKey,
    string? ForeignKeyTarget = null);

public sealed record PgTableNode(
    string Id,
    string Schema,
    string Name,
    string TableType,
    List<PgColumnNode> Columns)
{
    public string QualifiedName => $"{PgSqlStatementHelper.QuoteIdent(Schema)}.{PgSqlStatementHelper.QuoteIdent(Name)}";
    public string DisplayQualifiedName => $"{Schema}.{Name}";
}

public sealed record PgSchemaNode(
    string Id,
    string Name,
    List<PgTableNode> Tables);

public sealed record PgDatabaseCatalog(
    string Database,
    List<PgSchemaNode> Schemas,
    DateTimeOffset LoadedAt)
{
    public int TableCount => Schemas.Sum(s => s.Tables.Count);
    public IEnumerable<PgTableNode> AllTables => Schemas.SelectMany(s => s.Tables);
}

public sealed record PgQueryHistoryItem(
    Guid Id,
    DateTimeOffset Timestamp,
    string Database,
    string Sql,
    bool Succeeded,
    int DurationMs,
    int RowCount,
    string? ErrorMessage = null);

public static partial class PgSqlStatementHelper
{
    public sealed record ExtractedStatement(string Sql, int StartLine);

    private sealed record StatementSpan(int StartOffset, int EndOffset, string Sql, int StartLine);

    private static readonly HashSet<string> PgReserved = new(StringComparer.OrdinalIgnoreCase)
    {
        "all", "analyse", "analyze", "and", "any", "array", "as", "asc", "authorization",
        "binary", "both", "case", "cast", "check", "collate", "column", "constraint", "create",
        "default", "deferrable", "desc", "distinct", "do", "else", "end", "except", "false",
        "fetch", "for", "foreign", "from", "grant", "group", "having", "in", "initially",
        "intersect", "into", "is", "join", "leading", "left", "limit", "natural", "not", "null",
        "offset", "on", "only", "or", "order", "outer", "over", "primary", "references",
        "returning", "right", "select", "session_user", "similar", "some", "table", "then",
        "to", "trailing", "true", "union", "unique", "user", "using", "when", "where", "window"
    };

    public static string QuoteIdent(string name)
    {
        if (LowerIdentRegex().IsMatch(name) && !PgReserved.Contains(name))
            return name;
        return $"\"{name.Replace("\"", "\"\"", StringComparison.Ordinal)}\"";
    }

    public static int LineNumber(int offset, string source)
    {
        int clamped = Math.Clamp(offset, 0, source.Length);
        int line = 1;
        for (int i = 0; i < clamped; i++)
        {
            if (source[i] == '\n') line++;
        }
        return line;
    }

    public static ExtractedStatement ExtractStatement(string source, int selectionStart, int selectionLength)
    {
        if (string.IsNullOrEmpty(source))
            return new ExtractedStatement(string.Empty, 1);

        int totalLen = source.Length;
        if (selectionLength > 0)
        {
            int loc = Math.Clamp(selectionStart, 0, totalLen);
            int len = Math.Clamp(selectionLength, 0, totalLen - loc);
            var trimmed = source.Substring(loc, len).Trim();
            return new ExtractedStatement(trimmed, LineNumber(loc, source));
        }

        int caret = Math.Clamp(selectionStart, 0, totalLen);
        var statements = SplitStatements(source);
        if (statements.Count == 0)
            return new ExtractedStatement(string.Empty, 1);

        var hit = statements.FirstOrDefault(s => caret >= s.StartOffset && caret <= s.EndOffset);
        if (hit is not null)
            return new ExtractedStatement(hit.Sql, hit.StartLine);

        var prev = statements.LastOrDefault(s => s.EndOffset < caret);
        if (prev is not null)
            return new ExtractedStatement(prev.Sql, prev.StartLine);

        return new ExtractedStatement(statements[0].Sql, statements[0].StartLine);
    }

    private static List<StatementSpan> SplitStatements(string source)
    {
        int n = source.Length;
        var spans = new List<StatementSpan>();
        int segStart = 0;
        int i = 0;
        bool inSingle = false;
        bool inDouble = false;
        bool inLineComment = false;
        bool inBlockComment = false;
        string? dollarTag = null;

        void Flush(int end)
        {
            if (end <= segStart)
            {
                segStart = end;
                return;
            }
            var slice = source.Substring(segStart, end - segStart);
            var trimmed = slice.Trim();
            if (trimmed.Length > 0)
            {
                int leadOffset = segStart;
                while (leadOffset < end && source[leadOffset] is ' ' or '\t' or '\n' or '\r')
                    leadOffset++;
                spans.Add(new StatementSpan(segStart, end, trimmed, LineNumber(leadOffset, source)));
            }
            segStart = end;
        }

        string? MatchDollarTag(int idx)
        {
            if (idx >= n || source[idx] != '$') return null;
            int j = idx + 1;
            if (j < n && source[j] == '$') return "$$";
            if (j >= n) return null;
            char first = source[j];
            if (!(char.IsAsciiLetter(first) || first == '_')) return null;
            j++;
            while (j < n)
            {
                char u = source[j];
                if (u == '$') return source.Substring(idx, j - idx + 1);
                if (!(char.IsAsciiLetterOrDigit(u) || u == '_')) return null;
                j++;
            }
            return null;
        }

        while (i < n)
        {
            char u = source[i];
            char next = i + 1 < n ? source[i + 1] : '\0';

            if (inLineComment)
            {
                if (u == '\n') inLineComment = false;
                i++;
                continue;
            }
            if (inBlockComment)
            {
                if (u == '*' && next == '/')
                {
                    inBlockComment = false;
                    i += 2;
                    continue;
                }
                i++;
                continue;
            }
            if (dollarTag is not null)
            {
                if (u == '$' && i + dollarTag.Length <= n && string.CompareOrdinal(source, i, dollarTag, 0, dollarTag.Length) == 0)
                {
                    i += dollarTag.Length;
                    dollarTag = null;
                    continue;
                }
                i++;
                continue;
            }
            if (inSingle)
            {
                if (u == '\'')
                {
                    if (next == '\'') { i += 2; continue; }
                    inSingle = false;
                }
                i++;
                continue;
            }
            if (inDouble)
            {
                if (u == '"')
                {
                    if (next == '"') { i += 2; continue; }
                    inDouble = false;
                }
                i++;
                continue;
            }

            if (u == '-' && next == '-') { inLineComment = true; i += 2; continue; }
            if (u == '/' && next == '*') { inBlockComment = true; i += 2; continue; }
            if (u == '\'') { inSingle = true; i++; continue; }
            if (u == '"') { inDouble = true; i++; continue; }
            if (u == '$' && MatchDollarTag(i) is { } tag)
            {
                dollarTag = tag;
                i += tag.Length;
                continue;
            }
            if (u == ';')
            {
                Flush(i + 1);
                i++;
                continue;
            }
            i++;
        }

        Flush(n);
        return spans;
    }

    [GeneratedRegex(@"^[a-z_][a-z0-9_]*$")]
    private static partial Regex LowerIdentRegex();
}

/// <summary>
/// Manages local PostgreSQL Docker sandbox containers and executes SQL scripts / queries cleanly.
/// Gracefully reports Docker absence when Docker Desktop is not installed on Windows.
/// </summary>
public static partial class PgDockerRunner
{
    public const string NullSentinel = "__TG_NULL__";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public static string LocalProfilesStoragePath =>
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "Topograph",
            "pg-profiles.json");

    public static List<PgLocalMigrationProfile> LoadLocalProfiles()
    {
        try
        {
            if (!File.Exists(LocalProfilesStoragePath)) return [];
            var json = File.ReadAllText(LocalProfilesStoragePath, Encoding.UTF8);
            return JsonSerializer.Deserialize<List<PgLocalMigrationProfile>>(json, JsonOptions) ?? [];
        }
        catch
        {
            return [];
        }
    }

    public static void SaveLocalProfiles(IEnumerable<PgLocalMigrationProfile> profiles)
    {
        try
        {
            var dir = Path.GetDirectoryName(LocalProfilesStoragePath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            File.WriteAllText(LocalProfilesStoragePath, JsonSerializer.Serialize(profiles.ToList(), JsonOptions), Encoding.UTF8);
        }
        catch
        {
            // Ignore persistence IO errors
        }
    }

    public static List<PgLocalMigrationProfile> DiscoverLocalMigrationProfiles(string? workspacePath, PgDockerConfig config)
    {
        var saved = LoadLocalProfiles();
        var seen = new HashSet<string>(saved.Select(p => p.ExpandedSourcePath), StringComparer.OrdinalIgnoreCase);
        var discovered = new List<PgLocalMigrationProfile>(saved);

        void ScanDir(string? root)
        {
            if (string.IsNullOrWhiteSpace(root) || !Directory.Exists(root)) return;
            try
            {
                foreach (var file in Directory.EnumerateFiles(root, "*ModelSnapshot.cs", SearchOption.AllDirectories).Take(20))
                {
                    var norm = file.Replace('\\', '/').ToLowerInvariant();
                    if (norm.Contains("/bin/", StringComparison.Ordinal) || norm.Contains("/obj/", StringComparison.Ordinal))
                        continue;
                    var full = Path.GetFullPath(file);
                    if (!seen.Add(full)) continue;
                    var name = Path.GetFileNameWithoutExtension(file);
                    var dbName = name.Replace("ModelSnapshot", string.Empty, StringComparison.Ordinal)
                        .Replace("DbContext", string.Empty, StringComparison.Ordinal)
                        .ToLowerInvariant();
                    if (string.IsNullOrWhiteSpace(dbName)) dbName = config.Database;
                    discovered.Add(new PgLocalMigrationProfile
                    {
                        Id = $"auto-{Math.Abs(full.GetHashCode())}",
                        Name = name,
                        SourcePath = full,
                        Database = dbName,
                        Kind = "ef-snapshot"
                    });
                }
            }
            catch
            {
                // Ignore inaccessible dirs
            }
        }

        ScanDir(workspacePath);
        if (config.ExpandedSandboxPath is var sb && !string.Equals(sb, workspacePath, StringComparison.OrdinalIgnoreCase))
            ScanDir(sb);

        return discovered;
    }

    public static string? FindDockerBinary()
    {
        var envOverride = Environment.GetEnvironmentVariable("TOPOGRAPH_DOCKER");
        if (!string.IsNullOrWhiteSpace(envOverride) && File.Exists(envOverride))
            return envOverride;

        var candidates = new List<string>
        {
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Docker", "Docker", "resources", "bin", "docker.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "Docker", "Docker", "resources", "bin", "docker.exe"),
            "/usr/local/bin/docker",
            "/opt/homebrew/bin/docker",
            "/usr/bin/docker"
        };

        var pathEnv = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
        foreach (var dir in pathEnv.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            candidates.Add(Path.Combine(dir, OperatingSystem.IsWindows() ? "docker.exe" : "docker"));
        }

        foreach (var c in candidates)
        {
            try
            {
                if (File.Exists(c)) return c;
            }
            catch
            {
                // Ignore invalid path entries
            }
        }

        return null;
    }

    private static (int ExitCode, string Stdout, string Stderr) RunProcess(
        string executable,
        IEnumerable<string> arguments,
        string? cwd = null,
        string? stdinText = null,
        Dictionary<string, string>? envOverrides = null)
    {
        var psi = new ProcessStartInfo(executable)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = stdinText is not null,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8
        };
        if (!string.IsNullOrEmpty(cwd) && Directory.Exists(cwd))
            psi.WorkingDirectory = cwd;
        foreach (var arg in arguments)
            psi.ArgumentList.Add(arg);
        if (envOverrides is not null)
        {
            foreach (var kv in envOverrides)
                psi.Environment[kv.Key] = kv.Value;
        }

        try
        {
            using var proc = Process.Start(psi);
            if (proc is null)
                return (-1, string.Empty, "Failed to start docker process.");

            var outTask = proc.StandardOutput.ReadToEndAsync();
            var errTask = proc.StandardError.ReadToEndAsync();
            if (stdinText is not null)
            {
                using var sw = new StreamWriter(proc.StandardInput.BaseStream, new UTF8Encoding(false));
                sw.Write(stdinText);
                sw.Flush();
            }

            Task.WaitAll(outTask, errTask);
            proc.WaitForExit();
            return (proc.ExitCode, outTask.Result, errTask.Result);
        }
        catch (Exception ex)
        {
            return (-1, string.Empty, ex.Message);
        }
    }

    public static Task<PgDockerStatus> CheckStatusAsync(PgDockerConfig config) => Task.Run(() =>
    {
        var docker = FindDockerBinary();
        if (docker is null)
        {
            return new PgDockerStatus(
                DockerInstalled: false,
                DaemonRunning: false,
                ContainerRunning: false,
                Databases: [],
                Message: "Docker CLI not found. Install Docker Desktop to run local PostgreSQL queries.");
        }

        var info = RunProcess(docker, ["info", "--format", "{{.ServerVersion}}"]);
        if (info.ExitCode != 0)
        {
            return new PgDockerStatus(
                DockerInstalled: true,
                DaemonRunning: false,
                ContainerRunning: false,
                Databases: [],
                Message: "Docker daemon is not running. Start Docker Desktop to test SQL locally.");
        }

        var inspect = RunProcess(docker, ["inspect", "-f", "{{.State.Running}}", config.ContainerName]);
        bool isRunning = inspect.ExitCode == 0 && inspect.Stdout.Trim().Equals("true", StringComparison.OrdinalIgnoreCase);
        if (!isRunning)
        {
            return new PgDockerStatus(
                DockerInstalled: true,
                DaemonRunning: true,
                ContainerRunning: false,
                Databases: [],
                Message: $"Container '{config.ContainerName}' is stopped.");
        }

        var dbList = RunProcess(docker,
        [
            "exec", "-e", $"PGPASSWORD={config.Password}", config.ContainerName,
            "psql", "-U", config.User, "-d", "postgres", "-Atc",
            "SELECT datname FROM pg_database WHERE datistemplate = false ORDER BY datname;"
        ]);

        var dbs = dbList.ExitCode == 0
            ? dbList.Stdout.Split('\n').Select(s => s.Trim()).Where(s => s.Length > 0).ToList()
            : [];

        return new PgDockerStatus(
            DockerInstalled: true,
            DaemonRunning: true,
            ContainerRunning: true,
            Databases: dbs,
            Message: $"PostgreSQL ready on localhost:{config.Port} ({dbs.Count} DBs)");
    });

    public static Task<(bool Ok, string Message)> StartContainerAsync(PgDockerConfig config) => Task.Run(async () =>
    {
        var docker = FindDockerBinary();
        if (docker is null)
            return (false, "Docker CLI not found. Install Docker Desktop first.");

        var info = RunProcess(docker, ["info", "--format", "{{.ServerVersion}}"]);
        if (info.ExitCode != 0)
            return (false, "Docker daemon is not running. Open Docker Desktop first, then click Start PG.");

        var composePath = Path.Combine(config.ExpandedSandboxPath, "docker-compose.yml");
        (int ExitCode, string Stdout, string Stderr) res;
        if (File.Exists(composePath))
        {
            res = RunProcess(docker, ["compose", "up", "-d"], cwd: config.ExpandedSandboxPath,
                envOverrides: new Dictionary<string, string> { ["PG_SANDBOX_PORT"] = config.Port.ToString() });
        }
        else
        {
            var exists = RunProcess(docker, ["inspect", config.ContainerName]);
            if (exists.ExitCode == 0)
            {
                res = RunProcess(docker, ["start", config.ContainerName]);
            }
            else
            {
                res = RunProcess(docker,
                [
                    "run", "-d",
                    "--name", config.ContainerName,
                    "-e", $"POSTGRES_USER={config.User}",
                    "-e", $"POSTGRES_PASSWORD={config.Password}",
                    "-e", $"POSTGRES_DB={config.Database}",
                    "-p", $"{config.Port}:5432",
                    "postgres:16-alpine"
                ]);
            }
        }

        if (res.ExitCode != 0)
        {
            var msg = res.Stderr.Trim();
            return (false, msg.Length == 0 ? "Failed to start PostgreSQL container." : msg);
        }

        for (int attempt = 0; attempt < 40; attempt++)
        {
            var ready = RunProcess(docker, ["exec", config.ContainerName, "pg_isready", "-U", config.User]);
            if (ready.ExitCode == 0)
                return (true, $"PostgreSQL container '{config.ContainerName}' is ready on localhost:{config.Port}.");
            await Task.Delay(500).ConfigureAwait(false);
        }
        return (false, "Container started but PostgreSQL did not become ready within 20 seconds.");
    });

    public static Task<(bool Ok, string Message)> StopContainerAsync(PgDockerConfig config) => Task.Run(() =>
    {
        var docker = FindDockerBinary();
        if (docker is null) return (false, "Docker CLI not found.");
        var res = RunProcess(docker, ["stop", config.ContainerName]);
        if (res.ExitCode == 0)
            return (true, $"Stopped container '{config.ContainerName}'.");
        var msg = res.Stderr.Trim();
        return (false, msg.Length == 0 ? $"Failed to stop container '{config.ContainerName}'." : msg);
    });

    public static Task<(bool Ok, PgDatabaseCatalog? Catalog, string? ErrorMessage)> IntrospectDatabaseAsync(string database, PgDockerConfig config) => Task.Run(() =>
    {
        var docker = FindDockerBinary();
        if (docker is null) return (false, (PgDatabaseCatalog?)null, "Docker CLI not found.");

        const string catalogSql = """
            WITH pk_cols AS (
                SELECT c.conrelid, unnest(c.conkey) AS attnum
                FROM pg_constraint c
                WHERE c.contype = 'p'
            ),
            fk_cols AS (
                SELECT DISTINCT ON (c.conrelid, c.conkey[1])
                    c.conrelid,
                    c.conkey[1] AS attnum,
                    rn.nspname || '.' || rc.relname || '(' || ra.attname || ')' AS fk_target
                FROM pg_constraint c
                JOIN pg_class rc ON rc.oid = c.confrelid
                JOIN pg_namespace rn ON rn.oid = rc.relnamespace
                JOIN pg_attribute ra ON ra.attrelid = c.confrelid AND ra.attnum = c.confkey[1]
                WHERE c.contype = 'f'
                ORDER BY c.conrelid, c.conkey[1], c.conname
            )
            SELECT
                n.nspname,
                cls.relname,
                CASE cls.relkind
                    WHEN 'v' THEN 'VIEW'
                    WHEN 'm' THEN 'MAT VIEW'
                    ELSE 'TABLE'
                END AS table_type,
                a.attname,
                format_type(a.atttypid, a.atttypmod) AS data_type,
                CASE WHEN a.attnotnull THEN 'NO' ELSE 'YES' END AS is_nullable,
                CASE WHEN pk.attnum IS NOT NULL THEN 't' ELSE 'f' END AS is_pk,
                COALESCE(fk.fk_target, '') AS fk_target
            FROM pg_class cls
            JOIN pg_namespace n ON n.oid = cls.relnamespace
            JOIN pg_attribute a ON a.attrelid = cls.oid AND a.attnum > 0 AND NOT a.attisdropped
            LEFT JOIN pk_cols pk ON pk.conrelid = cls.oid AND pk.attnum = a.attnum
            LEFT JOIN fk_cols fk ON fk.conrelid = cls.oid AND fk.attnum = a.attnum
            WHERE cls.relkind IN ('r', 'p', 'v', 'm')
              AND n.nspname NOT IN ('pg_catalog', 'information_schema')
              AND n.nspname NOT LIKE 'pg_toast%'
              AND n.nspname NOT LIKE 'pg_temp%'
            ORDER BY n.nspname, cls.relname, a.attnum;
            """;

        var res = RunProcess(docker,
        [
            "exec", "-e", $"PGPASSWORD={config.Password}", config.ContainerName,
            "psql", "-U", config.User, "-d", database,
            "-At", "-F", "\t", "-c", catalogSql
        ]);

        if (res.ExitCode != 0)
        {
            var msg = res.Stderr.Trim();
            return (false, (PgDatabaseCatalog?)null, msg.Length == 0 ? "Schema introspection failed." : msg);
        }

        var schemaOrder = new List<string>();
        var schemaTablesOrder = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        var tableMeta = new Dictionary<string, (string Schema, string Name, string TableType)>(StringComparer.Ordinal);
        var tableColumns = new Dictionary<string, List<PgColumnNode>>(StringComparer.Ordinal);

        foreach (var rawLine in res.Stdout.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n'))
        {
            if (rawLine.Length == 0) continue;
            var cols = rawLine.Split('\t');
            if (cols.Length < 8) continue;
            var schema = cols[0];
            var table = cols[1];
            var tableType = cols[2];
            var colName = cols[3];
            var dataType = cols[4];
            bool isNullable = cols[5] == "YES";
            bool isPk = cols[6] == "t";
            var fkTarget = cols[7].Length == 0 ? null : cols[7];

            var tKey = $"{schema}.{table}";
            if (!schemaTablesOrder.ContainsKey(schema))
            {
                schemaOrder.Add(schema);
                schemaTablesOrder[schema] = [];
            }
            if (!tableMeta.ContainsKey(tKey))
            {
                schemaTablesOrder[schema].Add(tKey);
                tableMeta[tKey] = (schema, table, tableType);
                tableColumns[tKey] = [];
            }
            tableColumns[tKey].Add(new PgColumnNode(
                Id: $"{database}.{schema}.{table}.{colName}",
                Name: colName,
                DataType: dataType,
                IsNullable: isNullable,
                IsPrimaryKey: isPk,
                ForeignKeyTarget: fkTarget));
        }

        var schemas = schemaOrder.Select(sName =>
        {
            var tables = schemaTablesOrder[sName].Select(tKey =>
            {
                var meta = tableMeta[tKey];
                return new PgTableNode(
                    Id: $"{database}.{meta.Schema}.{meta.Name}",
                    Schema: meta.Schema,
                    Name: meta.Name,
                    TableType: meta.TableType,
                    Columns: tableColumns[tKey]);
            }).ToList();
            return new PgSchemaNode($"{database}.{sName}", sName, tables);
        }).ToList();

        return (true, new PgDatabaseCatalog(database, schemas, DateTimeOffset.UtcNow), (string?)null);
    });

    public static Task<(bool Ok, string Message)> EnsureDatabaseAsync(string name, PgDockerConfig config, bool fresh) => Task.Run(() =>
    {
        var safeDb = (name ?? string.Empty).Trim().Replace("\"", string.Empty, StringComparison.Ordinal);
        if (safeDb.Length == 0)
            return (false, "Database name cannot be empty.");

        var docker = FindDockerBinary();
        if (docker is null) return (false, "Docker CLI not found.");

        if (fresh)
        {
            var drop = RunProcess(docker,
            [
                "exec", "-e", $"PGPASSWORD={config.Password}", config.ContainerName,
                "psql", "-U", config.User, "-d", "postgres", "-v", "ON_ERROR_STOP=1", "-c",
                $"DROP DATABASE IF EXISTS \"{safeDb}\" WITH (FORCE);"
            ]);
            if (drop.ExitCode != 0)
                return (false, drop.Stderr.Trim());
        }

        var exists = RunProcess(docker,
        [
            "exec", "-e", $"PGPASSWORD={config.Password}", config.ContainerName,
            "psql", "-U", config.User, "-d", "postgres", "-Atc",
            $"SELECT 1 FROM pg_database WHERE datname = '{safeDb.Replace("'", "''", StringComparison.Ordinal)}';"
        ]);
        if (exists.Stdout.Trim() != "1")
        {
            var create = RunProcess(docker,
            [
                "exec", "-e", $"PGPASSWORD={config.Password}", config.ContainerName,
                "psql", "-U", config.User, "-d", "postgres", "-v", "ON_ERROR_STOP=1", "-c",
                $"CREATE DATABASE \"{safeDb}\";"
            ]);
            if (create.ExitCode != 0)
                return (false, create.Stderr.Trim());
        }
        return (true, $"Database '{safeDb}' ready.");
    });

    public static Task<PgQueryResult> ExecuteSqlAsync(string sql, string? database, PgDockerConfig config)
    {
        var targetDb = string.IsNullOrWhiteSpace(database) ? config.Database : database.Trim();
        return Task.Run(() =>
        {
            var sw = Stopwatch.StartNew();
            var docker = FindDockerBinary();
            if (docker is null)
            {
                return new PgQueryResult(false, [], [], [],
                    ErrorMessage: "Docker CLI not found. Install Docker Desktop to run PostgreSQL queries.",
                    Database: targetDb);
            }

            var res = RunProcess(docker,
            [
                "exec", "-i", "-e", $"PGPASSWORD={config.Password}", config.ContainerName,
                "psql", "-U", config.User, "-d", targetDb,
                "-v", "ON_ERROR_STOP=1", "--pset=pager=off", "--csv", "-P", $"null={NullSentinel}"
            ], stdinText: sql);

            sw.Stop();
            int elapsedMs = (int)sw.ElapsedMilliseconds;
            var stderrLines = res.Stderr.Replace("\r\n", "\n", StringComparison.Ordinal)
                .Split('\n')
                .Select(l => l.Trim())
                .Where(l => l.Length > 0)
                .ToList();

            if (res.ExitCode != 0)
            {
                var errText = stderrLines.Count == 0 ? res.Stdout.Trim() : string.Join('\n', stderrLines);
                int? errLine = null;
                var m = ErrorLineRegex().Match(errText);
                if (m.Success && int.TryParse(m.Groups[1].Value, out int parsedLine))
                    errLine = parsedLine;
                return new PgQueryResult(
                    Succeeded: false,
                    Columns: [],
                    Rows: [],
                    Notices: stderrLines.Where(l => l.StartsWith("NOTICE:", StringComparison.Ordinal)).ToList(),
                    ErrorMessage: errText.Length == 0 ? $"psql exited with code {res.ExitCode}" : errText,
                    ErrorLine: errLine,
                    DurationMs: elapsedMs,
                    RowCount: 0,
                    Database: targetDb);
            }

            var (columns, rows, tags) = ParseCsvOutput(res.Stdout);
            var notices = new List<string>(tags);
            notices.AddRange(stderrLines);
            return new PgQueryResult(
                Succeeded: true,
                Columns: columns,
                Rows: rows,
                Notices: notices,
                DurationMs: elapsedMs,
                RowCount: rows.Count,
                Database: targetDb);
        });
    }

    public static (List<string> Columns, List<List<string>> Rows, List<string> Tags) ParseCsvOutput(string stdout)
    {
        var normalized = (stdout ?? string.Empty).Replace("\r\n", "\n", StringComparison.Ordinal);
        var dataLines = new List<string>();
        var tags = new List<string>();
        foreach (var line in normalized.Split('\n'))
        {
            var trimmed = line.Trim();
            if (trimmed.Length == 0) continue;
            if (PsqlTagRegex().IsMatch(trimmed) && !trimmed.Contains(',', StringComparison.Ordinal))
                tags.Add(trimmed);
            else
                dataLines.Add(line);
        }

        if (dataLines.Count == 0)
            return ([], [], tags);

        var table = ParseCsv(string.Join('\n', dataLines));
        if (table.Count == 0)
            return ([], [], tags);

        return (table[0], table.Skip(1).ToList(), tags);
    }

    private static List<List<string>> ParseCsv(string input)
    {
        var rows = new List<List<string>>();
        var row = new List<string>();
        var field = new StringBuilder();
        bool inQuotes = false;
        int i = 0;
        int len = input.Length;

        while (i < len)
        {
            char ch = input[i];
            if (inQuotes)
            {
                if (ch == '"')
                {
                    if (i + 1 < len && input[i + 1] == '"')
                    {
                        field.Append('"');
                        i += 2;
                        continue;
                    }
                    inQuotes = false;
                }
                else
                {
                    field.Append(ch);
                }
            }
            else
            {
                if (ch == '"') inQuotes = true;
                else if (ch == ',') { row.Add(field.ToString()); field.Clear(); }
                else if (ch == '\n') { row.Add(field.ToString()); rows.Add(row); row = []; field.Clear(); }
                else field.Append(ch);
            }
            i++;
        }

        if (field.Length > 0 || row.Count > 0)
        {
            row.Add(field.ToString());
            rows.Add(row);
        }

        return rows;
    }

    [GeneratedRegex(@"LINE\s+(\d+):")]
    private static partial Regex ErrorLineRegex();

    [GeneratedRegex(@"^(?:CREATE|ALTER|DROP|INSERT|UPDATE|DELETE|TRUNCATE|COMMENT|DO|SET|BEGIN|COMMIT|ROLLBACK|GRANT|REVOKE|ANALYZE|VACUUM)\b")]
    private static partial Regex PsqlTagRegex();
}
