namespace SchemaShift.Core.Diff;

public enum DiffKind
{
    TableMissingInTarget,
    TableMissingInSource,
    ColumnMissingInTarget,
    ColumnMissingInSource,
    TypeDifferent,
    LengthDifferent,
    NullabilityDifferent
}

public sealed record SchemaDifference(DiffKind Kind, string Table, string? Column, string Detail);