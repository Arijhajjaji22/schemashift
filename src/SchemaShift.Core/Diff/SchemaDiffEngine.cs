using SchemaShift.Core.Model;

namespace SchemaShift.Core.Diff;

public static class SchemaDiffEngine
{
    public static IReadOnlyList<SchemaDifference> Compare(DatabaseSchema source, DatabaseSchema target)
    {
        var diffs = new List<SchemaDifference>();
        var targetTables = target.Tables.ToDictionary(t => t.Name, StringComparer.OrdinalIgnoreCase);
        var sourceNames = source.Tables.Select(t => t.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var st in source.Tables)
        {
            if (!targetTables.TryGetValue(st.Name, out var tt))
            {
                diffs.Add(new(DiffKind.TableMissingInTarget, st.Name, null,
                    $"La table {st.Name} n'existe pas dans la cible."));
                continue;
            }
            CompareColumns(st, tt, diffs);
        }

        foreach (var tt in target.Tables.Where(t => !sourceNames.Contains(t.Name)))
            diffs.Add(new(DiffKind.TableMissingInSource, tt.Name, null,
                $"La table {tt.Name} n'existe que dans la cible."));

        return diffs;
    }

    private static void CompareColumns(Table source, Table target, List<SchemaDifference> diffs)
    {
        var targetCols = target.Columns.ToDictionary(c => c.Name, StringComparer.OrdinalIgnoreCase);
        var sourceNames = source.Columns.Select(c => c.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var sc in source.Columns)
        {
            if (!targetCols.TryGetValue(sc.Name, out var tc))
            {
                diffs.Add(new(DiffKind.ColumnMissingInTarget, source.Name, sc.Name,
                    $"La colonne {source.Name}.{sc.Name} n'existe pas dans la cible."));
                continue;
            }

            if (sc.CanonicalType != tc.CanonicalType)
                diffs.Add(new(DiffKind.TypeDifferent, source.Name, sc.Name,
                    $"Type {sc.CanonicalType} (source) contre {tc.CanonicalType} (cible)."));
            else if (sc.CanonicalType == CanonicalType.String && sc.Length != tc.Length)
                diffs.Add(new(DiffKind.LengthDifferent, source.Name, sc.Name,
                    $"Longueur {sc.Length} (source) contre {tc.Length} (cible)."));

            if (sc.IsNullable != tc.IsNullable)
                diffs.Add(new(DiffKind.NullabilityDifferent, source.Name, sc.Name,
                    $"Nullable : {sc.IsNullable} (source) contre {tc.IsNullable} (cible)."));
        }

        foreach (var tc in target.Columns.Where(c => !sourceNames.Contains(c.Name)))
            diffs.Add(new(DiffKind.ColumnMissingInSource, source.Name, tc.Name,
                $"La colonne {source.Name}.{tc.Name} n'existe que dans la cible."));
    }
}