namespace SchemaShift.Core.Model;

public sealed record Column(
    string Name,
    CanonicalType CanonicalType,
    string NativeType,
    int? Length = null,
    int? Precision = null,
    int? Scale = null,
    bool IsNullable = true,
    bool IsIdentity = false,
    string? DefaultValue = null,
    string? Comment = null);

public sealed record ForeignKey(
    string Name,
    IReadOnlyList<string> Columns,
    string RefSchema,
    string RefTable,
    IReadOnlyList<string> RefColumns,
    string? OnDelete = null);

public sealed record IndexDef(string Name, IReadOnlyList<string> Columns, bool IsUnique);

public sealed record Table(
    string SchemaName,
    string Name,
    IReadOnlyList<Column> Columns,
    IReadOnlyList<string> PrimaryKey,
    IReadOnlyList<ForeignKey> ForeignKeys,
    IReadOnlyList<IndexDef> Indexes,
    string? Comment = null);

public sealed record DatabaseSchema(string Dialect, string DatabaseName, IReadOnlyList<Table> Tables);