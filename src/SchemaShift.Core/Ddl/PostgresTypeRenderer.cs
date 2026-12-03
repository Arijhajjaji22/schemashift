using SchemaShift.Core.Model;

namespace SchemaShift.Core.Ddl;

/// <summary>Convertit une colonne canonique en type PostgreSQL.</summary>
public static class PostgresTypeRenderer
{
    public static string Render(Column c) => c.CanonicalType switch
    {
        CanonicalType.SmallInt => "SMALLINT",
        CanonicalType.Integer => "INTEGER",
        CanonicalType.BigInt => "BIGINT",
        CanonicalType.Decimal => c.Precision is int p ? $"NUMERIC({p},{c.Scale ?? 0})" : "NUMERIC",
        CanonicalType.Float => "DOUBLE PRECISION",
        CanonicalType.Boolean => "BOOLEAN",
        CanonicalType.String => c.Length is int n and > 0 ? $"VARCHAR({n})" : "VARCHAR",
        CanonicalType.Text => "TEXT",
        CanonicalType.Date => "DATE",
        CanonicalType.Time => "TIME",
        CanonicalType.DateTime => "TIMESTAMP",
        CanonicalType.DateTimeTz => "TIMESTAMPTZ",
        CanonicalType.Guid => "UUID",
        CanonicalType.Binary => "BYTEA",
        CanonicalType.Json => "JSONB",
        _ => "TEXT"
    };
}