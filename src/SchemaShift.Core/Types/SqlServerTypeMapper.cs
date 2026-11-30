using SchemaShift.Core.Model;

namespace SchemaShift.Core.Types;

/// <summary>Règles déterministes : type natif SQL Server -> type canonique.</summary>
public static class SqlServerTypeMapper
{
    public static CanonicalType ToCanonical(string nativeType, int? length) => nativeType.ToLowerInvariant() switch
    {
        "tinyint" or "smallint" => CanonicalType.SmallInt,
        "int" => CanonicalType.Integer,
        "bigint" => CanonicalType.BigInt,
        "decimal" or "numeric" or "money" or "smallmoney" => CanonicalType.Decimal,
        "float" or "real" => CanonicalType.Float,
        "bit" => CanonicalType.Boolean,
        "char" or "nchar" or "varchar" or "nvarchar" => length is -1 ? CanonicalType.Text : CanonicalType.String,
        "text" or "ntext" or "xml" => CanonicalType.Text,
        "date" => CanonicalType.Date,
        "time" => CanonicalType.Time,
        "datetime" or "datetime2" or "smalldatetime" => CanonicalType.DateTime,
        "datetimeoffset" => CanonicalType.DateTimeTz,
        "uniqueidentifier" => CanonicalType.Guid,
        "binary" or "varbinary" or "image" or "timestamp" or "rowversion" => CanonicalType.Binary,
        _ => CanonicalType.Unknown
    };
}
