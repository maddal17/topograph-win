using Topograph.Core;
using Xunit;

namespace Topograph.Core.Tests;

public class Phase3StructuredCompareTests
{
    [Fact]
    public void SqlSchemaDiff_DetectsTablesColumnsIndexesAndReverseEngineersPgCatalog()
    {
        const string baseSql = """
            CREATE TABLE users (
              id uuid NOT NULL PRIMARY KEY,
              email varchar(120) NOT NULL,
              legacy_flag boolean DEFAULT false
            );

            CREATE TABLE legacy_logs (
              id integer PRIMARY KEY
            );
            """;

        const string targetSql = """
            CREATE TABLE users (
              id uuid NOT NULL PRIMARY KEY,
              email varchar(255) NOT NULL,
              display_name text
            );

            CREATE TABLE orders (
              id uuid NOT NULL PRIMARY KEY,
              user_id uuid NOT NULL,
              FOREIGN KEY (user_id) REFERENCES users (id)
            );

            CREATE INDEX idx_orders_user_id ON orders (user_id);
            """;

        var result = SqlSchemaDiffEngine.Diff(baseSql, targetSql);
        Assert.Equal(CompareStrategy.SqlSchemaDiff, result.Report.Strategy);
        Assert.Contains(result.Report.Items, i => i.Kind == DiagramDiffKind.Added && i.Label == "orders");
        Assert.Contains(result.Report.Items, i => i.Kind == DiagramDiffKind.Removed && i.Label == "legacy_logs");
        Assert.Contains(result.Report.Items, i => i.Kind == DiagramDiffKind.Added && i.Label == "users.display_name");
        Assert.Contains(result.Report.Items, i => i.Kind == DiagramDiffKind.Removed && i.Label == "users.legacy_flag");
        Assert.Contains(result.Report.Items, i => i.Kind == DiagramDiffKind.Modified && i.Label == "users.email");
        Assert.Contains("CREATE TABLE orders", result.MigrationSql);
        Assert.Contains("ALTER TABLE users ADD COLUMN", result.MigrationSql);
        Assert.Contains("ALTER TABLE users ALTER COLUMN", result.MigrationSql);
        Assert.Contains("TYPE varchar(255)", result.MigrationSql);
        Assert.Contains("DROP TABLE IF EXISTS legacy_logs", result.MigrationSql);
        Assert.Contains("REVIEW (destructive)", result.MigrationSql);
        Assert.Contains("CREATE INDEX IF NOT EXISTS", result.MigrationSql);

        // DBML diff smoke test
        const string dbmlBase = """
            Table accounts {
              id int [pk]
              name varchar(50)
            }
            """;
        const string dbmlTarget = """
            Table accounts {
              id int [pk]
              name varchar(120)
              status varchar(20)
            }
            """;
        var dbmlDiff = SqlSchemaDiffEngine.Diff(dbmlBase, dbmlTarget);
        Assert.Contains(dbmlDiff.Report.Items, i => i.Kind == DiagramDiffKind.Added && i.Label == "accounts.status");
        Assert.Contains(dbmlDiff.Report.Items, i => i.Kind == DiagramDiffKind.Modified && i.Label == "accounts.name");

        // Live PG catalog reverse-engineering round-trip
        var catalog = new PgDatabaseCatalog(
            "sandbox",
            [
                new PgSchemaNode(
                    "public",
                    "public",
                    [
                        new PgTableNode(
                            "public.customers",
                            "public",
                            "customers",
                            "BASE TABLE",
                            [
                                new PgColumnNode("c1", "id", "uuid", false, true),
                                new PgColumnNode("c2", "name", "text", false, false)
                            ]),
                        new PgTableNode(
                            "public.invoices",
                            "public",
                            "invoices",
                            "BASE TABLE",
                            [
                                new PgColumnNode("i1", "id", "uuid", false, true),
                                new PgColumnNode("i2", "customer_id", "uuid", false, false, "public.customers(id)")
                            ])
                    ])
            ],
            DateTimeOffset.UtcNow);

        var ddl = SqlSchemaDiffEngine.GenerateDdl(catalog);
        Assert.Contains("CREATE TABLE customers", ddl);
        Assert.Contains("REFERENCES public.customers (id)", ddl);
        var parsed = SqlSchemaParser.Parse(ddl);
        Assert.Equal(2, parsed.Tables.Count);
    }

    [Fact]
    public void OpenApiAndStructuredDataDiff_JsonAndYaml()
    {
        const string apiBaseJson = """
            {
              "openapi": "3.0.3",
              "paths": {
                "/users": {
                  "get": {
                    "parameters": [{ "name": "limit", "in": "query", "required": false, "schema": { "type": "integer" } }],
                    "responses": { "200": { "description": "OK" } }
                  },
                  "delete": {
                    "responses": { "204": { "description": "Deleted" } }
                  }
                }
              }
            }
            """;
        const string apiTargetJson = """
            {
              "openapi": "3.0.3",
              "paths": {
                "/users": {
                  "get": {
                    "parameters": [
                      { "name": "limit", "in": "query", "required": true, "schema": { "type": "integer" } },
                      { "name": "tenantId", "in": "header", "required": true, "schema": { "type": "string" } }
                    ],
                    "responses": { "200": { "description": "OK" } }
                  },
                  "post": {
                    "responses": { "201": { "description": "Created" } }
                  }
                }
              }
            }
            """;

        var apiReport = OpenApiDiffEngine.Diff(apiBaseJson, apiTargetJson);
        Assert.Equal(CompareStrategy.OpenApiDiff, apiReport.Strategy);
        Assert.Contains(apiReport.Items, i => i.ElementType.StartsWith("BREAKING", StringComparison.Ordinal) && i.Label == "DELETE /users");
        Assert.Contains(apiReport.Items, i => i.ElementType.StartsWith("BREAKING", StringComparison.Ordinal) && i.Label.Contains("tenantId", StringComparison.Ordinal));
        Assert.Contains(apiReport.Items, i => i.ElementType.StartsWith("NON-BREAKING", StringComparison.Ordinal) && i.Label == "POST /users");
        Assert.StartsWith("BREAKING", apiReport.Items[0].ElementType, StringComparison.Ordinal);

        const string apiBaseYaml = """
            openapi: 3.0.3
            paths:
              /orders:
                get:
                  responses:
                    '200':
                      description: OK
            """;
        const string apiTargetYaml = """
            openapi: 3.0.3
            paths:
              /orders:
                post:
                  responses:
                    '201':
                      description: Created
            """;
        var yamlApiReport = OpenApiDiffEngine.Diff(apiBaseYaml, apiTargetYaml);
        Assert.Contains(yamlApiReport.Items, i => i.ElementType.StartsWith("BREAKING", StringComparison.Ordinal) && i.Label == "GET /orders");
        Assert.Contains(yamlApiReport.Items, i => i.ElementType.StartsWith("NON-BREAKING", StringComparison.Ordinal) && i.Label == "POST /orders");

        const string jBase = """{ "service": "payments", "retries": 3, "tags": ["v1", "core"] }""";
        const string jTarget = """{ "service": "payments", "retries": 5, "timeoutMs": 2000, "tags": ["v2", "core"] }""";
        var jReport = StructuredDataDiffEngine.Diff(jBase, jTarget);
        Assert.Equal(CompareStrategy.JsonDataDiff, jReport.Strategy);
        Assert.Contains(jReport.Items, i => i.Kind == DiagramDiffKind.Modified && i.Label == "$.retries");
        Assert.Contains(jReport.Items, i => i.Kind == DiagramDiffKind.Added && i.Label == "$.timeoutMs");
        Assert.Contains(jReport.Items, i => i.Kind == DiagramDiffKind.Modified && i.Label == "$.tags[0]");

        const string yBase = "service: billing\nretries: 2\n";
        const string yTarget = "service: billing\nretries: 4\ntimeout: 5000\n";
        var yReport = StructuredDataDiffEngine.Diff(yBase, yTarget);
        Assert.Contains(yReport.Items, i => i.Kind == DiagramDiffKind.Modified && i.Label == "$.retries");
        Assert.Contains(yReport.Items, i => i.Kind == DiagramDiffKind.Added && i.Label == "$.timeout");
    }
}
