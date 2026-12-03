using SchemaShift.Core.Diff;
using SchemaShift.Core.Model;
using Xunit;

namespace SchemaShift.Tests;

public class SchemaDiffEngineTests
{
    private static Column C(string name, CanonicalType type, bool nullable = false, int? length = null)
        => new(name, type, "x", Length: length, IsNullable: nullable);

    private static Table T(string name, params Column[] cols)
        => new("dbo", name, cols, new List<string>(), new List<ForeignKey>(), new List<IndexDef>());

    private static DatabaseSchema S(params Table[] tables) => new("test", "db", tables);

    [Fact]
    public void Schemas_identiques_donnent_zero_difference()
    {
        var a = S(T("Orders", C("Id", CanonicalType.Integer)));
        var b = S(T("Orders", C("Id", CanonicalType.Integer)));
        Assert.Empty(SchemaDiffEngine.Compare(a, b));
    }

    [Fact]
    public void Les_noms_sont_compares_sans_tenir_compte_de_la_casse()
    {
        var a = S(T("Orders", C("OrderID", CanonicalType.Integer)));
        var b = S(T("orders", C("orderid", CanonicalType.Integer)));
        Assert.Empty(SchemaDiffEngine.Compare(a, b));
    }

    [Fact]
    public void Detecte_une_table_absente_de_la_cible()
    {
        var a = S(T("Orders", C("Id", CanonicalType.Integer)), T("Audit", C("Id", CanonicalType.Integer)));
        var b = S(T("Orders", C("Id", CanonicalType.Integer)));
        var diff = Assert.Single(SchemaDiffEngine.Compare(a, b));
        Assert.Equal(DiffKind.TableMissingInTarget, diff.Kind);
        Assert.Equal("Audit", diff.Table);
    }

    [Fact]
    public void Detecte_une_table_presente_uniquement_dans_la_cible()
    {
        var a = S(T("Orders", C("Id", CanonicalType.Integer)));
        var b = S(T("Orders", C("Id", CanonicalType.Integer)), T("Logs", C("Id", CanonicalType.Integer)));
        var diff = Assert.Single(SchemaDiffEngine.Compare(a, b));
        Assert.Equal(DiffKind.TableMissingInSource, diff.Kind);
    }

    [Fact]
    public void Detecte_un_type_different()
    {
        var a = S(T("Orders", C("Flag", CanonicalType.Boolean)));
        var b = S(T("Orders", C("Flag", CanonicalType.Integer)));
        var diff = Assert.Single(SchemaDiffEngine.Compare(a, b));
        Assert.Equal(DiffKind.TypeDifferent, diff.Kind);
        Assert.Equal("Flag", diff.Column);
    }

    [Fact]
    public void Detecte_une_longueur_differente()
    {
        var a = S(T("Customers", C("Name", CanonicalType.String, length: 100)));
        var b = S(T("Customers", C("Name", CanonicalType.String, length: 50)));
        Assert.Equal(DiffKind.LengthDifferent, Assert.Single(SchemaDiffEngine.Compare(a, b)).Kind);
    }

    [Fact]
    public void Detecte_une_nullabilite_differente()
    {
        var a = S(T("Orders", C("Qty", CanonicalType.Integer, nullable: false)));
        var b = S(T("Orders", C("Qty", CanonicalType.Integer, nullable: true)));
        Assert.Equal(DiffKind.NullabilityDifferent, Assert.Single(SchemaDiffEngine.Compare(a, b)).Kind);
    }

    [Fact]
    public void Des_noms_differents_donnent_deux_differences_ce_que_le_ML_resoudra()
    {
        var a = S(T("Orders", C("Qty", CanonicalType.Integer)));
        var b = S(T("Orders", C("quantity", CanonicalType.Integer)));
        var diffs = SchemaDiffEngine.Compare(a, b);
        Assert.Equal(2, diffs.Count);
        Assert.Contains(diffs, d => d.Kind == DiffKind.ColumnMissingInTarget && d.Column == "Qty");
        Assert.Contains(diffs, d => d.Kind == DiffKind.ColumnMissingInSource && d.Column == "quantity");
    }
}