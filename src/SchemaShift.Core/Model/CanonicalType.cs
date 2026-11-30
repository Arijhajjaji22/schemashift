namespace SchemaShift.Core.Model;

/// <summary>Types neutres, indépendants du SGBD.</summary>
public enum CanonicalType
{
    Unknown, SmallInt, Integer, BigInt, Decimal, Float, Boolean,
    String, Text, Date, Time, DateTime, DateTimeTz, Guid, Binary, Json
}
