# PostgreSQL database definition

This article provides a breakdown of the definition structure for PostgreSQL database items.

## Supported formats

PostgreSQL database items support the `pgschema` format. If you don't specify a format, `pgschema` is used.

A `pgschema` definition describes the schema of the database: tables, views, materialized views, functions, stored procedures, aggregates, user-defined types, domains, sequences, and privileges. It doesn't include the data stored in tables, credentials or other secrets, connection details, or the item's sensitivity label.

## Definition parts

This table lists the PostgreSQL database definition parts.

| Definition part path | Type | Required | Description |
|--|--|--|--|
| `definition.pgschema` | ZIP archive | true | The database schema, packaged as a ZIP archive of SQL files. A definition contains exactly one `definition.pgschema` part. See [definition.pgschema archive](#definitionpgschema-archive). |
| `.platform` | PlatformDetails (JSON) | false | Describes common details of the item, such as its display name and description. See [Platform file](https://learn.microsoft.com/rest/api/fabric/articles/item-management/definitions/postgresql-database-definition#platform-file). |

Both parts use the `InlineBase64` payload type.

## definition.pgschema archive

The Base64-decoded payload of the `definition.pgschema` part is a ZIP archive with the following contents.

| Path | Type | Required | Description |
|--|--|--|--|
| `manifest.json` | Manifest (JSON) | true | Identifies the definition format and version. See [Manifest](#manifest). |
| `main.sql` | SQL | true | The entry script, which includes the other SQL files of the definition. See [main.sql](#mainsql). |
| `<schema>/types/*.sql` | SQL | false | User-defined type declarations. |
| `<schema>/domains/*.sql` | SQL | false | Domain declarations. |
| `<schema>/sequences/*.sql` | SQL | false | Sequence declarations. |
| `<schema>/functions/*.sql` | SQL | false | Function declarations and source. |
| `<schema>/procedures/*.sql` | SQL | false | Stored procedure declarations and source. |
| `<schema>/aggregates/*.sql` | SQL | false | Aggregate declarations. |
| `<schema>/tables/*.sql` | SQL | false | Table declarations, with their constraints, indexes, and triggers. |
| `<schema>/views/*.sql` | SQL | false | View declarations. |
| `<schema>/materialized_views/*.sql` | SQL | false | Materialized view declarations, with their indexes and comments. |
| `<schema>/privileges/*.sql` | SQL | false | Object and column `GRANT` and `REVOKE` statements. |
| `<schema>/default_privileges/*.sql` | SQL | false | Schema-scoped default `GRANT` and `REVOKE` statements. |

`manifest.json` and `main.sql` are at the archive root. Every other SQL file starts with its PostgreSQL schema name, for example `public/tables/orders.sql` for a table in the `public` schema. Get Definition returns the layout in the table, with one file per database object. When you create or update a definition, include each SQL file by its exact archive-relative path in `main.sql`.

The archive must follow these rules:

- Paths are relative and use forward slashes (`/`). A path can't start with `/`, contain `:`, or contain empty, `.`, or `..` segments.
- The archive can't contain directory entries. For example, if you create the archive with the `zip` command-line tool, use the `-D` option.
- Every file except `manifest.json` has the `.sql` extension. SQL files other than `main.sql` can't be empty.
- Files are UTF-8 encoded text.
- Paths are unique, regardless of case.

## Manifest

`manifest.json` identifies the format and version of the definition. It contains exactly the following properties, and no others.

| Property | Type | Required | Description |
|--|--|--|--|
| `$schema` | String | true | The manifest JSON schema. Must be `https://developer.microsoft.com/json-schemas/fabric/item/postgreSQLDatabase/definition/manifest/1.0.0/schema.json`. |
| `format` | String | true | The definition format. Must be `pgschema`. |
| `version` | String | true | The definition format version. Must be `1.0.0`. |

### Manifest example

```json
{
  "$schema": "https://developer.microsoft.com/json-schemas/fabric/item/postgreSQLDatabase/definition/manifest/1.0.0/schema.json",
  "format": "pgschema",
  "version": "1.0.0"
}
```

## main.sql

`main.sql` contains only blank lines, `--` comments, and `\i` directives. Include each SQL file exactly once, one directive per line, using its full path relative to the archive root. A directive must point to a file, not a directory. Don't put include directives in the other SQL files.

Don't put `CREATE SCHEMA` or other SQL statements in `main.sql`. The service creates missing managed schemas.

Include files in dependency order. For example, include a table before the views that reference it. When you get a definition, the returned `main.sql` includes each object file in dependency order.

### main.sql example

```sql
\i sales/tables/orders.sql
\i sales/views/order_totals.sql
```

### Platform file example

```json
{
  "$schema": "https://developer.microsoft.com/json-schemas/fabric/gitIntegration/platformProperties/2.0.0/schema.json",
  "metadata": {
    "type": "PostgreSQLDatabase",
    "displayName": "SalesOperations",
    "description": "Order schema and customer totals for sales operations."
  },
  "config": {
    "version": "2.0",
    "logicalId": "6f2c4590-6138-4a21-8c7d-501cd3077e9b"
  }
}
```

## Definition example

This example defines a `sales` schema with an `orders` table and an `order_totals` view. Besides `manifest.json` and `main.sql` from the earlier examples, the archive contains the following files.

`sales/tables/orders.sql`:

```sql
CREATE TABLE sales.orders (
    order_id bigint PRIMARY KEY,
    customer_id bigint NOT NULL,
    total_amount numeric(12, 2) NOT NULL CHECK (total_amount >= 0)
);
```

`sales/views/order_totals.sql`:

```sql
CREATE VIEW sales.order_totals AS
SELECT customer_id, sum(total_amount) AS total_amount
FROM sales.orders
GROUP BY customer_id;
```

The definition contains the Base64-encoded archive in the `definition.pgschema` part, and the Base64-encoded platform file in the `.platform` part.

```json
{
  "format": "pgschema",
  "parts": [
    {
      "path": "definition.pgschema",
      "payload": "UEsDBBQAAAAAAAAAISgN3c61pgAAAKYAAAANAAAAbWFuaWZlc3QuanNvbnsiJHNjaGVtYSI6Imh0dHBzOi8vZGV2ZWxvcGVyLm1pY3Jvc29mdC5jb20vanNvbi1zY2hlbWFzL2ZhYnJpYy9pdGVtL3Bvc3RncmVTUUxEYXRhYmFzZS9kZWZpbml0aW9uL21hbmlmZXN0LzEuMC4wL3NjaGVtYS5qc29uIiwiZm9ybWF0IjoicGdzY2hlbWEiLCJ2ZXJzaW9uIjoiMS4wLjAifQpQSwMEFAAAAAAAAAAhKG2W9BY7AAAAOwAAAAgAAABtYWluLnNxbFxpIHNhbGVzL3RhYmxlcy9vcmRlcnMuc3FsClxpIHNhbGVzL3ZpZXdzL29yZGVyX3RvdGFscy5zcWwKUEsDBBQAAAAAAAAAISib6C0hpAAAAKQAAAAXAAAAc2FsZXMvdGFibGVzL29yZGVycy5zcWxDUkVBVEUgVEFCTEUgc2FsZXMub3JkZXJzICgKICAgIG9yZGVyX2lkIGJpZ2ludCBQUklNQVJZIEtFWSwKICAgIGN1c3RvbWVyX2lkIGJpZ2ludCBOT1QgTlVMTCwKICAgIHRvdGFsX2Ftb3VudCBudW1lcmljKDEyLCAyKSBOT1QgTlVMTCBDSEVDSyAodG90YWxfYW1vdW50ID49IDApCik7ClBLAwQUAAAAAAAAACEoo3LeeYAAAACAAAAAHAAAAHNhbGVzL3ZpZXdzL29yZGVyX3RvdGFscy5zcWxDUkVBVEUgVklFVyBzYWxlcy5vcmRlcl90b3RhbHMgQVMKU0VMRUNUIGN1c3RvbWVyX2lkLCBzdW0odG90YWxfYW1vdW50KSBBUyB0b3RhbF9hbW91bnQKRlJPTSBzYWxlcy5vcmRlcnMKR1JPVVAgQlkgY3VzdG9tZXJfaWQ7ClBLAQIUABQAAAAAAAAAISgN3c61pgAAAKYAAAANAAAAAAAAAAAAAAAAAAAAAABtYW5pZmVzdC5qc29uUEsBAhQAFAAAAAAAAAAhKG2W9BY7AAAAOwAAAAgAAAAAAAAAAAAAAAAA0QAAAG1haW4uc3FsUEsBAhQAFAAAAAAAAAAhKJvoLSGkAAAApAAAABcAAAAAAAAAAAAAAAAAMgEAAHNhbGVzL3RhYmxlcy9vcmRlcnMuc3FsUEsBAhQAFAAAAAAAAAAhKKNy3nmAAAAAgAAAABwAAAAAAAAAAAAAAAAACwIAAHNhbGVzL3ZpZXdzL29yZGVyX3RvdGFscy5zcWxQSwUGAAAAAAQABAAAAQAAxQIAAAAA",
      "payloadType": "InlineBase64"
    },
    {
      "path": ".platform",
      "payload": "eyIkc2NoZW1hIjoiaHR0cHM6Ly9kZXZlbG9wZXIubWljcm9zb2Z0LmNvbS9qc29uLXNjaGVtYXMvZmFicmljL2dpdEludGVncmF0aW9uL3BsYXRmb3JtUHJvcGVydGllcy8yLjAuMC9zY2hlbWEuanNvbiIsIm1ldGFkYXRhIjp7InR5cGUiOiJQb3N0Z3JlU1FMRGF0YWJhc2UiLCJkaXNwbGF5TmFtZSI6IlNhbGVzT3BlcmF0aW9ucyIsImRlc2NyaXB0aW9uIjoiT3JkZXIgc2NoZW1hIGFuZCBjdXN0b21lciB0b3RhbHMgZm9yIHNhbGVzIG9wZXJhdGlvbnMuIn0sImNvbmZpZyI6eyJ2ZXJzaW9uIjoiMi4wIiwibG9naWNhbElkIjoiNmYyYzQ1OTAtNjEzOC00YTIxLThjN2QtNTAxY2QzMDc3ZTliIn19Cg==",
      "payloadType": "InlineBase64"
    }
  ]
}
```
