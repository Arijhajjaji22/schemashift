using Microsoft.Data.SqlClient;
using SchemaShift.Core.Abstractions;
using SchemaShift.Core.Model;
using SchemaShift.Core.Types;

namespace SchemaShift.Extractors;

public sealed class SqlServerExtractor : ISchemaExtractor
{
    public string Dialect => "mssql";

    private const string ColumnsSql = @"
SELECT s.name, t.name, c.name, ty.name, c.max_length, c.precision, c.scale,
       c.is_nullable, c.is_identity, dc.definition
FROM sys.tables t
JOIN sys.schemas s ON s.schema_id = t.schema_id
JOIN sys.columns c ON c.object_id = t.object_id
JOIN sys.types ty ON ty.user_type_id = c.user_type_id
LEFT JOIN sys.default_constraints dc
       ON dc.parent_object_id = c.object_id AND dc.parent_column_id = c.column_id
WHERE t.is_ms_shipped = 0
ORDER BY s.name, t.name, c.column_id";

    public async Task<DatabaseSchema> ExtractAsync(string connectionString, CancellationToken ct = default)
    {
        await using var conn = new SqlConnection(connectionString);
        await conn.OpenAsync(ct);

        var columnsByTable = new Dictionary<(string Schema, string Table), List<Column>>();

        await using (var cmd = new SqlCommand(ColumnsSql, conn))
        await using (var r = await cmd.ExecuteReaderAsync(ct))
        {
            while (await r.ReadAsync(ct))
            {
                var key = (r.GetString(0), r.GetString(1));
                var native = r.GetString(3);
                int rawLength = r.GetInt16(4);

                // nvarchar/nchar : max_length est en octets (2 octets par caractère)
                int? length = rawLength == -1 ? -1
                    : native is "nvarchar" or "nchar" ? rawLength / 2
                    : native is "varchar" or "char" or "varbinary" or "binary" ? rawLength
                    : null;

                var canonical = SqlServerTypeMapper.ToCanonical(native, length);
                bool isDecimal = canonical == CanonicalType.Decimal;

                var column = new Column(
                    Name: r.GetString(2),
                    CanonicalType: canonical,
                    NativeType: length is > 0 ? $"{native}({length})" : native,
                    Length: canonical == CanonicalType.String ? length : null,
                    Precision: isDecimal ? r.GetByte(5) : null,
                    Scale: isDecimal ? r.GetByte(6) : null,
                    IsNullable: r.GetBoolean(7),
                    IsIdentity: r.GetBoolean(8),
                    DefaultValue: r.IsDBNull(9) ? null : r.GetString(9));

                if (!columnsByTable.TryGetValue(key, out var list))
                    columnsByTable[key] = list = new List<Column>();
                list.Add(column);
            }
        }

        var tables = columnsByTable.Select(kv => new Table(
            SchemaName: kv.Key.Schema,
            Name: kv.Key.Table,
            Columns: kv.Value,
            PrimaryKey: new List<string>(),
            ForeignKeys: new List<ForeignKey>(),
            Indexes: new List<IndexDef>())).ToList();

        return new DatabaseSchema(Dialect, conn.Database, tables);
    }
}