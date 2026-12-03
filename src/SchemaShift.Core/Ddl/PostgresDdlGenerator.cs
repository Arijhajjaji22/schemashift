using System.Text;
using SchemaShift.Core.Diff;
using SchemaShift.Core.Model;

namespace SchemaShift.Core.Ddl;

public static class PostgresDdlGenerator
{
    public static string Generate(
        IReadOnlyList<SchemaDifference> diffs,
        DatabaseSchema source,
        DatabaseSchema target,
        string defaultSchema = "public")
    {
        var sourceTables = source.Tables.ToDictionary(t => t.Name, StringComparer.OrdinalIgnoreCase);
        var targetTables = target.Tables.ToDictionary(t => t.Name, StringComparer.OrdinalIgnoreCase);

        var creates = new List<string>();
        var alters = new List<string>();
        var foreignKeys = new List<string>();
        var indexes = new List<string>();

        foreach (var d in diffs)
        {
            if (d.Kind == DiffKind.TableMissingInTarget)
            {
                if (!sourceTables.TryGetValue(d.Table, out var table)) continue;
                creates.Add(CreateTable(table, defaultSchema));
                foreignKeys.AddRange(table.ForeignKeys.Select(fk => AddForeignKey(table, fk, defaultSchema)));
                indexes.AddRange(table.Indexes.Select(ix => CreateIndex(table, ix, defaultSchema)));
            }
            else
            {
                var sql = BuildAlter(d, sourceTables, targetTables);
                if (sql is not null) alters.Add(sql);
            }
        }

        var sb = new StringBuilder("-- Script généré par SchemaShift (PostgreSQL). À relire avant exécution.\n");
        AppendSection(sb, "Création des tables", creates);
        AppendSection(sb, "Modifications de colonnes", alters);
        AppendSection(sb, "Clés étrangères", foreignKeys);
        AppendSection(sb, "Index", indexes);
        return sb.ToString();
    }

    private static void AppendSection(StringBuilder sb, string title, List<string> items)
    {
        if (items.Count == 0) return;
        sb.Append($"\n-- {title}\n");
        foreach (var item in items) sb.Append(item).Append('\n');
    }

    private static string? BuildAlter(
        SchemaDifference d,
        Dictionary<string, Table> sourceTables,
        Dictionary<string, Table> targetTables)
    {
        if (d.Column is null) return null;
        if (!sourceTables.TryGetValue(d.Table, out var st) || !targetTables.TryGetValue(d.Table, out var tt))
            return null;

        var sc = FindColumn(st, d.Column);
        if (sc is null) return null;
        var tc = FindColumn(tt, d.Column);

        var table = Qualified(tt.SchemaName, tt.Name);
        var col = Quote((tc ?? sc).Name);

        switch (d.Kind)
        {
            case DiffKind.ColumnMissingInTarget:
                var add = $"ALTER TABLE {table} ADD COLUMN {ColumnDefinition(sc)};";
                if (!sc.IsNullable && !sc.IsIdentity && TranslateDefault(sc) is null)
                    add = "-- ATTENTION : colonne NOT NULL sans valeur par défaut, échouera si la table contient des lignes.\n" + add;
                return add;

            case DiffKind.NullabilityDifferent:
                return sc.IsNullable
                    ? $"ALTER TABLE {table} ALTER COLUMN {col} DROP NOT NULL;"
                    : $"-- ATTENTION : échouera s'il existe déjà des valeurs NULL.\nALTER TABLE {table} ALTER COLUMN {col} SET NOT NULL;";

            case DiffKind.TypeDifferent:
                var type = PostgresTypeRenderer.Render(sc);
                return $"-- ATTENTION : conversion de type, vérifier les données.\nALTER TABLE {table} ALTER COLUMN {col} TYPE {type} USING {col}::{type};";

            case DiffKind.LengthDifferent:
                var newType = PostgresTypeRenderer.Render(sc);
                var alter = $"ALTER TABLE {table} ALTER COLUMN {col} TYPE {newType};";
                if (sc.Length is int a && tc?.Length is int b && a < b)
                    alter = "-- ATTENTION : réduction de longueur, risque de troncature des données.\n" + alter;
                return alter;

            default:
                return null; // éléments présents uniquement dans la cible : rien à générer
        }
    }

    private static string CreateTable(Table t, string defaultSchema)
    {
        var lines = t.Columns.Select(c => "    " + ColumnDefinition(c)).ToList();
        if (t.PrimaryKey.Count > 0)
            lines.Add($"    PRIMARY KEY ({string.Join(", ", t.PrimaryKey.Select(Quote))})");

        return $"CREATE TABLE {Qualified(MapSchema(t.SchemaName, defaultSchema), t.Name)} (\n{string.Join(",\n", lines)}\n);";
    }

    private static string AddForeignKey(Table t, ForeignKey fk, string defaultSchema)
    {
        var sql = $"ALTER TABLE {Qualified(MapSchema(t.SchemaName, defaultSchema), t.Name)} " +
                  $"ADD CONSTRAINT {Quote(fk.Name)} FOREIGN KEY ({string.Join(", ", fk.Columns.Select(Quote))}) " +
                  $"REFERENCES {Qualified(MapSchema(fk.RefSchema, defaultSchema), fk.RefTable)} " +
                  $"({string.Join(", ", fk.RefColumns.Select(Quote))})";
        if (!string.IsNullOrWhiteSpace(fk.OnDelete))
            sql += $" ON DELETE {fk.OnDelete.Replace('_', ' ')}";
        return sql + ";";
    }

    private static string CreateIndex(Table t, IndexDef ix, string defaultSchema)
    {
        var unique = ix.IsUnique ? "UNIQUE " : "";
        return $"CREATE {unique}INDEX {Quote(ix.Name)} ON {Qualified(MapSchema(t.SchemaName, defaultSchema), t.Name)} " +
               $"({string.Join(", ", ix.Columns.Select(Quote))});";
    }

    private static string ColumnDefinition(Column c)
    {
        var sb = new StringBuilder($"{Quote(c.Name)} {PostgresTypeRenderer.Render(c)}");
        if (c.IsIdentity)
        {
            sb.Append(" GENERATED ALWAYS AS IDENTITY");
        }
        else
        {
            if (!c.IsNullable) sb.Append(" NOT NULL");
            var def = TranslateDefault(c);
            if (def is not null) sb.Append(" DEFAULT ").Append(def);
        }
        return sb.ToString();
    }

    private static string? TranslateDefault(Column c)
    {
        if (string.IsNullOrWhiteSpace(c.DefaultValue)) return null;

        var v = c.DefaultValue.Trim();
        while (v.Length >= 2 && v[0] == '(' && v[^1] == ')')
            v = v[1..^1].Trim();

        switch (v.ToLowerInvariant())
        {
            case "getdate()":
            case "sysdatetime()":
            case "current_timestamp":
                return "now()";
            case "newid()":
                return "gen_random_uuid()";
        }

        if (c.CanonicalType == CanonicalType.Boolean)
        {
            if (v == "1") return "TRUE";
            if (v == "0") return "FALSE";
        }

        if (v.StartsWith("N'", StringComparison.Ordinal)) v = v[1..];
        return v;
    }

    private static Column? FindColumn(Table t, string name)
        => t.Columns.FirstOrDefault(c => string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase));

    private static string MapSchema(string schema, string defaultSchema)
        => string.Equals(schema, "dbo", StringComparison.OrdinalIgnoreCase) ? defaultSchema : schema;

    private static string Qualified(string schema, string name) => $"{Quote(schema)}.{Quote(name)}";

    private static string Quote(string identifier) => "\"" + identifier.Replace("\"", "\"\"") + "\"";
}