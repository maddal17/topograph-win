using System.Text;
using Topograph.Core;
using Xunit;

namespace Topograph.Core.Tests;

public class SqlDdlAndDbmlTests
{
    [Fact]
    public async Task SqlDdlAndDbmlSupport_MatchesMacContractEndToEnd()
    {
        // 1. Classification & mode detection
        Assert.Equal(WorkspaceFileKind.SqlDdl, WorkspaceScanner.ClassifyFile("schema.sql", false));
        Assert.Equal(WorkspaceFileKind.SqlDdl, WorkspaceScanner.ClassifyFile("schema.ddl", false));
        Assert.Equal(WorkspaceFileKind.SqlDdl, WorkspaceScanner.ClassifyFile("schema.dbml", false));
        Assert.Equal(DiagramDocumentMode.SqlDdl, BpmnSupport.DetectMode("schema.sql", ""));
        Assert.Equal(DiagramDocumentMode.SqlDdl, BpmnSupport.DetectMode("schema.dbml", ""));
        Assert.Equal(DiagramDocumentMode.SqlDdl, BpmnSupport.DetectMode(null, SqlDdlSupport.StarterEcommerceSqlDdl));
        Assert.Equal(DiagramDocumentMode.SqlDdl, BpmnSupport.DetectMode(null, SqlDdlSupport.StarterEcommerceDbml));

        // 2. Dialect detection
        Assert.Equal(SqlDialect.PostgreSql, SqlDdlSupport.DetectDialect(SqlDdlSupport.StarterEcommerceSqlDdl));
        Assert.Equal(SqlDialect.SqlServer, SqlDdlSupport.DetectDialect("CREATE TABLE [dbo].[users] (id UNIQUEIDENTIFIER PRIMARY KEY, name NVARCHAR(100));"));
        Assert.Equal(SqlDialect.Oracle, SqlDdlSupport.DetectDialect("CREATE TABLE users (id NUMBER(19) PRIMARY KEY, name VARCHAR2(100));"));
        Assert.Equal(SqlDialect.MySql, SqlDdlSupport.DetectDialect("CREATE TABLE `users` (id BIGINT AUTO_INCREMENT PRIMARY KEY);"));
        Assert.Equal(SqlDialect.Sqlite, SqlDdlSupport.DetectDialect("CREATE TABLE users (id INTEGER PRIMARY KEY AUTOINCREMENT);"));
        Assert.Equal(SqlDialect.Oracle, SqlDdlSupport.DetectDialect("-- @topograph-layout {\"dialect\":\"oracle\"}\nCREATE TABLE t (id INT);"));

        // 3. Validator & summary
        Assert.Null(SqlDdlValidator.Validate(SqlDdlSupport.StarterEcommerceSqlDdl));
        Assert.Null(SqlDdlValidator.Validate(SqlDdlSupport.StarterEcommerceDbml));
        Assert.NotNull(SqlDdlValidator.Validate(""));

        var unclosedParen = SqlDdlValidator.Validate("CREATE TABLE broken (\n  id uuid PRIMARY KEY\n");
        Assert.NotNull(unclosedParen);
        Assert.Equal(1, unclosedParen!.Line);

        var unclosedStr = SqlDdlValidator.Validate("CREATE TABLE t (\n  s varchar(10) DEFAULT 'oops\n);");
        Assert.NotNull(unclosedStr);
        Assert.Equal(2, unclosedStr!.Line);

        var sqlSummary = SqlDdlValidator.QuickSummary(SqlDdlSupport.StarterEcommerceSqlDdl, "commerce.sql");
        Assert.Equal(SqlSchemaSyntax.Sql, sqlSummary.Syntax);
        Assert.Equal(4, sqlSummary.TableCount);
        Assert.Equal(3, sqlSummary.RelationCount);

        var dbmlSummary = SqlDdlValidator.QuickSummary(SqlDdlSupport.StarterEcommerceDbml, "commerce.dbml");
        Assert.Equal(SqlSchemaSyntax.Dbml, dbmlSummary.Syntax);
        Assert.Equal(4, dbmlSummary.TableCount);
        Assert.True(dbmlSummary.RelationCount >= 2);

        // 4. Syntax highlighting & context-aware autocomplete
        var tokens = SqlDdlSyntaxHighlighter.Tokenize(SqlDdlSupport.StarterEcommerceSqlDdl + "\n-- @topograph-layout {\"dialect\":\"postgresql\"}\n");
        Assert.Contains(tokens, t => t.Kind == PlantUmlTokenKind.Directive);
        Assert.Contains(tokens, t => t.Kind == PlantUmlTokenKind.TypeKeyword);
        Assert.Contains(tokens, t => t.Kind == PlantUmlTokenKind.Preprocessor);

        const string refText = "CREATE TABLE users (id uuid PRIMARY KEY);\nCREATE TABLE orders (user_id uuid REFERENCES us";
        var (_, _, items) = SqlDdlAutocompleteEngine.Complete(refText, refText.Length, forceTrigger: true);
        Assert.Contains(items, i => i.InsertText.Contains("users (id)", StringComparison.Ordinal));

        const string dbmlRefText = "Table users {\n  id uuid [pk]\n}\nRef: orders.user_id > us";
        var (_, _, dbmlItems) = SqlDdlAutocompleteEngine.Complete(dbmlRefText, dbmlRefText.Length, forceTrigger: true);
        Assert.Contains(dbmlItems, i => i.InsertText.Contains("users.id", StringComparison.Ordinal));

        // 5. Built-in templates
        Assert.Contains(TemplateStore.FactoryBuiltIns, t => t.Id == "sql-ddl-ecommerce" && t.Kind == DiagramKind.SqlDdl);
        Assert.Contains(TemplateStore.FactoryBuiltIns, t => t.Id == "dbml-schema" && t.Kind == DiagramKind.Dbml);

        // 6. CLI validation & Workspace filter
        var tempRoot = Path.Combine(Path.GetTempPath(), $"TopographSQLTest-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempRoot);
        try
        {
            var tempSql = Path.Combine(tempRoot, "commerce.sql");
            var tempDbml = Path.Combine(tempRoot, "commerce.dbml");
            var badSql = Path.Combine(tempRoot, "broken.sql");
            File.WriteAllText(tempSql, SqlDdlSupport.StarterEcommerceSqlDdl, Encoding.UTF8);
            File.WriteAllText(tempDbml, SqlDdlSupport.StarterEcommerceDbml, Encoding.UTF8);
            File.WriteAllText(badSql, "CREATE TABLE broken (\n  id uuid\n", Encoding.UTF8);

            Assert.Equal(0, await TopographCli.RunAsync(["validate", tempSql, "--json"]));
            Assert.Equal(0, await TopographCli.RunAsync(["validate", tempDbml, "--json"]));
            Assert.Equal(2, await TopographCli.RunAsync(["validate", badSql, "--json"]));

            var scan = WorkspaceScanner.Scan(tempRoot);
            var onlySql = WorkspaceScanner.FlattenVisible(
                scan.RootNode,
                WorkspaceScanner.AllDirectoryPaths(scan.RootNode),
                "",
                WorkspaceFileTypeFilter.SqlDdl);
            Assert.Equal(3, onlySql.Count);
        }
        finally
        {
            Directory.Delete(tempRoot, recursive: true);
        }
    }
}
