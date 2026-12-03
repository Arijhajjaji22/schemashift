using Npgsql;
using SchemaShift.Core.Abstractions;
using SchemaShift.Core.Model;
using SchemaShift.Core.Types;

namespace SchemaShift.Extractors;

public sealed class PostgresExtractor : ISchemaExtractor
{
    public string Dialect => "pg";

    private const string SystemSchemas = "n.nspname NOT IN ('pg_catalog','information_schema') AND n.nspname NOT LIKE 'pg_toast%'";

    private const string ColumnsSql = @"
SELECT n.nspname, c.relname, a.attname, t.typname, a.atttypmod,
       NOT a.attnotnull, a.attidentity IN ('a','d'),
       pg_get_expr(d.adbin, d.adrelid), format_type(a.atttypid, a.atttypmod)
FROM pg_class c
JOIN pg_namespace n ON n.oid = c.relnamespace
JOIN pg_attribute a ON a.attrelid = c.oid AND a.attnum > 0 AND NOT a.attisdropped
JOIN pg_type t ON t.oid = a.atttypid
LEFT JOIN pg_attrdef d ON d.adrelid = c.oid AND d.adnum = a.attnum
WHERE c.relkind IN ('r','p') AND " + SystemSchemas + @"
ORDER BY n.nspname, c.relname, a.attnum";

    private const string PrimaryKeysSql = @"
SELECT n.nspname, c.relname, a.attname
FROM pg_constraint con
JOIN pg_class c ON c.oid = con.conrelid
JOIN pg_namespace n ON n.oid = c.relnamespace
CROSS JOIN LATERAL unnest(con.conkey) WITH ORDINALITY AS k(attnum, ord)
JOIN pg_attribute a ON a.attrelid = c.oid AND a.attnum = k.attnum
WHERE con.contype = 'p' AND " + SystemSchemas + @"
ORDER BY n.nspname, c.relname, k.ord";

    private const string ForeignKeysSql = @"
SELECT con.conname, n.nspname, c.relname, rn.nspname, rc.relname,
  (SELECT array_agg(a.attname::text ORDER BY k.ord)
     FROM unnest(con.conkey) WITH ORDINALITY AS k(attnum, ord)
     JOIN pg_attribute a ON a.attrelid = con.conrelid AND a.attnum = k.attnum),
  (SELECT array_agg(a.attname::text ORDER BY k.ord)
     FROM unnest(con.confkey) WITH ORDINALITY AS k(attnum, ord)
     JOIN pg_attribute a ON a.attrelid = con.confrelid AND a.attnum = k.attnum),
  con.confdeltype::text
FROM pg_constraint con
JOIN pg_class c ON c.oid = con.conrelid
JOIN pg_namespace n ON n.oid = c.relnamespace
JOIN pg_class rc ON rc.oid = con.confrelid
JOIN pg_namespace rn ON rn.oid = rc.relnamespace
WHERE con.contype = 'f' AND " + SystemSchemas;

    private const string IndexesSql = @"
SELECT n.nspname, t.relname, ic.relname, i.indisunique,
  (SELECT array_agg(a.attname::text ORDER BY k.ord)
     FROM unnest(i.indkey::int2[]) WITH ORDINALITY AS k(attnum, ord)
     JOIN pg_attribute a ON a.attrelid = t.oid AND a.attnum = k.attnum
     WHERE k.attnum > 0)
FROM pg_index i
JOIN pg_class t ON t.oid = i.indrelid
JOIN pg_class ic ON ic.oid = i.indexrelid
JOIN pg_namespace n ON n.oid = t.relnamespace
WHERE NOT i.indisprimary AND t.relkind IN ('r','p') AND " + SystemSchemas;

    public async Task<DatabaseSchema> ExtractAsync(string connectionString, CancellationToken ct = default)
    {
        await using var conn = new NpgsqlConnection(connectionString);
        await conn.OpenAsync(ct);

        var columns = new Dictionary<(string Schema, string Table), List<Column>>();
        var primaryKeys = new Dictionary<(string Schema, string Table), List<string>>();
        var foreignKeys = new Dictionary<(string Schema, string Table), List<ForeignKey>>();
        var indexes = new Dictionary<(string Schema, string Table), List<IndexDef>>();

        await using (var cmd = new NpgsqlCommand(ColumnsSql, conn))
        await using (var r = await cmd.ExecuteReaderAsync(ct))
        {
            while (await r.ReadAsync(ct))
            {
                var key = (r.GetString(0), r.GetString(1));
                var typname = r.GetString(3);
                int typmod = r.GetInt32(4);
                var canonical = PostgresTypeMapper.ToCanonical(typname);

                int? length = null, precision = null, scale = null;
                if (canonical == CanonicalType.String && typmod > 4)
                    length = typmod - 4;
                if (canonical == CanonicalType.Decimal && typmod >= 4)
                {
                    precision = ((typmod - 4) >> 16) & 0xFFFF;
                    scale = (typmod - 4) & 0xFFFF;
                }

                var column = new Column(
                    Name: r.GetString(2),
                    CanonicalType: canonical,
                    NativeType: r.GetString(8),
                    Length: length,
                    Precision: precision,
                    Scale: scale,
                    IsNullable: r.GetBoolean(5),
                    IsIdentity: r.GetBoolean(6),
                    DefaultValue: r.IsDBNull(7) ? null : r.GetString(7));

                GetList(columns, key).Add(column);
            }
        }

        await using (var cmd = new NpgsqlCommand(PrimaryKeysSql, conn))
        await using (var r = await cmd.ExecuteReaderAsync(ct))
        {
            while (await r.ReadAsync(ct))
                GetList(primaryKeys, (r.GetString(0), r.GetString(1))).Add(r.GetString(2));
        }

        await using (var cmd = new NpgsqlCommand(ForeignKeysSql, conn))
        await using (var r = await cmd.ExecuteReaderAsync(ct))
        {
            while (await r.ReadAsync(ct))
            {
                var fk = new ForeignKey(
                    Name: r.GetString(0),
                    Columns: r.GetFieldValue<string[]>(5),
                    RefSchema: r.GetString(3),
                    RefTable: r.GetString(4),
                    RefColumns: r.GetFieldValue<string[]>(6),
                    OnDelete: MapOnDelete(r.GetString(7)));
                GetList(foreignKeys, (r.GetString(1), r.GetString(2))).Add(fk);
            }
        }

        await using (var cmd = new NpgsqlCommand(IndexesSql, conn))
        await using (var r = await cmd.ExecuteReaderAsync(ct))
        {
            while (await r.ReadAsync(ct))
            {
                if (r.IsDBNull(4)) continue; // index sur expression uniquement
                var ix = new IndexDef(r.GetString(2), r.GetFieldValue<string[]>(4), r.GetBoolean(3));
                GetList(indexes, (r.GetString(0), r.GetString(1))).Add(ix);
            }
        }

        var tables = columns.Select(kv => new Table(
            SchemaName: kv.Key.Schema,
            Name: kv.Key.Table,
            Columns: kv.Value,
            PrimaryKey: primaryKeys.GetValueOrDefault(kv.Key) ?? new List<string>(),
            ForeignKeys: foreignKeys.GetValueOrDefault(kv.Key) ?? new List<ForeignKey>(),
            Indexes: indexes.GetValueOrDefault(kv.Key) ?? new List<IndexDef>())).ToList();

        return new DatabaseSchema(Dialect, conn.Database, tables);
    }

    private static List<T> GetList<T>(Dictionary<(string Schema, string Table), List<T>> map, (string, string) key)
    {
        if (!map.TryGetValue(key, out var list))
            map[key] = list = new List<T>();
        return list;
    }

    private static string? MapOnDelete(string code) => code switch
    {
        "c" => "CASCADE",
        "n" => "SET_NULL",
        "d" => "SET_DEFAULT",
        "r" => "RESTRICT",
        _ => null // 'a' = NO ACTION, comportement par défaut
    };
}