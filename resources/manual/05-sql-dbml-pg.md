# SQL DDL, DBML & PostgreSQL

Supported extensions: `.sql`, `.ddl`, `.dbml`.

## Visual ER Designer

Open any `.sql` DDL or `.dbml` file to view and edit a **dbdiagram-style ER canvas** with crow's-foot connectors:

- Drag-to-connect Foreign Keys (`1:1`, `1:N`, automatic `M:N` join tables).
- Edit tables, columns, indexes, and constraints in the **Inspector (`⌘3`)**.
- Use the **Quick-Entry Composer** to write compact shorthand and expand it into clean DDL/DBML with inferred FK types and auto-named constraints.
- Convert instantly between **SQL ↔ DBML** and across 5 dialects: **PostgreSQL**, **MySQL**, **SQL Server**, **Oracle**, and **SQLite**.
- Export your schema to a **PlantUML ER** diagram in one click.

## Local Docker PostgreSQL Workbench

Topograph connects to a local PostgreSQL Docker sandbox (configured under **Settings → Local PostgreSQL Docker Sandbox**).

- **Database Navigator** (`⇧⌘D`): Start/stop the container, browse databases → schemas → tables/views → columns (with PK/FK/NN badges), filter by name, preview rows, count rows, or double-click names to insert at cursor.
- **SQL Query Console**: Switch between **ER**, **Split**, and **Console** views. Run the selected statement (`⌘↩`), run the full script (`⇧⌘↩`), or run `EXPLAIN (ANALYZE, BUFFERS)`.
- **Data Grid & History**: Inspect typed results with NULL vs. empty-string distinction, copy/export results as **CSV**, **JSON**, or **Markdown**, and re-run past queries from **History**.

## Reverse-Engineer & Schema Diff

- **Visualize Live Schema as ER**: Right-click any database or schema in the **Database Navigator** and choose **Visualize as ER Diagram** to generate PostgreSQL DDL directly into the ER Designer.
- **Diff Active SQL vs. Live DB**: Click **Diff vs. PG** in the SQL toolbar (or right-click a database/schema/profile in the navigator) to compare your draft schema or EF Core snapshot against the live local PG database and inspect the generated **`ALTER TABLE` migration SQL**. Destructive `DROP` statements are clearly marked for manual review.

## EF Core Migrations Extractor

Choose **Import EF Core Migrations to SQL…** (from the Start screen SQL menu, Toolbar `New`, or CLI `topograph extract-ddl`) and pick a `*ModelSnapshot.cs` file or Migrations folder to extract a clean PostgreSQL copy-image DDL.
