using SchemaShift.Core.Model;

namespace SchemaShift.Core.Types;

/// <summary>Convertit un nom de type PostgreSQL (pg_type.typname) en type canonique.</summary>
public static class PostgresTypeMapper
{
    public static CanonicalType ToCanonical(string typname) => typname.ToLowerInvariant() switch
    {
        "int2" => CanonicalType.SmallInt,
        "int4" => CanonicalType.Integer,
        "int8" => CanonicalType.BigInt,
        "numeric" => CanonicalType.Decimal,
        "float4" or "float8" => CanonicalType.Float,
        "bool" => CanonicalType.Boolean,
        "varchar" or "bpchar" => CanonicalType.String,
        "text" => CanonicalType.Text,
        "date" => CanonicalType.Date,
        "time" or "timetz" => CanonicalType.Time,
        "timestamp" => CanonicalType.DateTime,
        "timestamptz" => CanonicalType.DateTimeTz,
        "uuid" => CanonicalType.Guid,
        "bytea" => CanonicalType.Binary,
        "json" or "jsonb" => CanonicalType.Json,
        _ => CanonicalType.Unknown
    };
}