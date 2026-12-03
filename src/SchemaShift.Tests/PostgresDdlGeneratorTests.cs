using SchemaShift.Core.Ddl;
using SchemaShift.Core.Diff;
using SchemaShift.Core.Model;
using Xunit;

namespace SchemaShift.Tests;

public class PostgresDdlGeneratorTests
{
    private static Column C(string name, CanonicalType type, bool nullable = false,
        int? length = null, bool identity = false, string? def = null)
        => new(name, type, "x", Length: length, IsNullable: nullable, IsIdentity: identity, DefaultValue: def);

    private static Table T(string name, params Column[] cols)
        => new("dbo", name, cols, new List<string>(), new List<ForeignKey>(), new List<IndexDef>());

    private static DatabaseSchema S(params Table[] tables) => new("test", "db", tables);

    private static string Gen(DatabaseSchema source, DatabaseSchema target)
        => PostgresDdlGenerator.Generate(SchemaDiffEngine.Compare(source, target), source, target);

    [Fact]
    public void Genere_un_create_table_avec_cle_primaire_et_identite()
    {
        var table = new Table("dbo", "Customers",
            new[] { C("Id", CanonicalType.Integer, identity: true), C("Name", CanonicalType.String, length: 100) },
            new[] { "Id" }, new List<ForeignKey>(), new List<IndexDef>());

        var sql = Gen(S(table), S());

        Assert.Contains("CREATE TABLE \"public\".\"Customers\"", sql);
        Assert.Contains("\"Id\" INTEGER GENERATED ALWAYS AS IDENTITY", sql);
        Assert.Contains("\"Name\" VARCHAR(100) NOT NULL", sql);
        Assert.Contains("PRIMARY KEY (\"Id\")", sql);
    }

    [Fact]
    public void Genere_un_add_column()
    {
        var a = S(T("Orders", C("Id", CanonicalType.Integer), C("Note", CanonicalType.String, nullable: true, length: 200)));
        var b = S(T("Orders", C("Id", CanonicalType.Integer)));

        Assert.Contains("ALTER TABLE \"dbo\".\"Orders\" ADD COLUMN \"Note\" VARCHAR(200);", Gen(a, b));
    }

    [Fact]
    public void Avertit_pour_une_colonne_not_null_sans_defaut()
    {
        var a = S(T("Orders", C("Id", CanonicalType.Integer), C("Qty", CanonicalType.Integer)));
        var b = S(T("Orders", C("Id", CanonicalType.Integer)));

        Assert.Contains("ATTENTION", Gen(a, b));
    }

    [Fact]
    public void Genere_set_et_drop_not_null()
    {
        var notNull = S(T("Orders", C("Qty", CanonicalType.Integer, nullable: false)));
        var nullable = S(T("Orders", C("Qty", CanonicalType.Integer, nullable: true)));

        Assert.Contains("SET NOT NULL", Gen(notNull, nullable));
        Assert.Contains("DROP NOT NULL", Gen(nullable, notNull));
    }

    [Fact]
    public void Avertit_d_une_troncature_quand_la_longueur_diminue()
    {
        var a = S(T("Customers", C("Name", CanonicalType.String, length: 50)));
        var b = S(T("Customers", C("Name", CanonicalType.String, length: 100)));

        var sql = Gen(a, b);

        Assert.Contains("troncature", sql);
        Assert.Contains("TYPE VARCHAR(50)", sql);
    }

    [Fact]
    public void Genere_un_changement_de_type_avec_using()
    {
        var a = S(T("Orders", C("Flag", CanonicalType.Boolean)));
        var b = S(T("Orders", C("Flag", CanonicalType.Integer)));

        Assert.Contains("TYPE BOOLEAN USING \"Flag\"::BOOLEAN", Gen(a, b));
    }

    [Fact]
    public void Traduit_les_valeurs_par_defaut_SQL_Server()
    {
        var table = T("Events",
            C("CreatedAt", CanonicalType.DateTime, def: "(getdate())"),
            C("Active", CanonicalType.Boolean, def: "((0))"));

        var sql = Gen(S(table), S());

        Assert.Contains("DEFAULT now()", sql);
        Assert.Contains("DEFAULT FALSE", sql);
    }

    [Fact]
    public void Ignore_les_elements_presents_uniquement_dans_la_cible()
    {
        var a = S(T("Orders", C("Id", CanonicalType.Integer)));
        var b = S(T("Orders", C("Id", CanonicalType.Integer)), T("Logs", C("Id", CanonicalType.Integer)));

        Assert.DoesNotContain("Logs", Gen(a, b));
    }

    [Fact]
    public void Genere_cles_etrangeres_et_index_apres_les_tables()
    {
        var orders = new Table("dbo", "Orders",
            new[] { C("Id", CanonicalType.Integer), C("CustId", CanonicalType.Integer), C("OrderDate", CanonicalType.DateTime) },
            new[] { "Id" },
            new[] { new ForeignKey("FK_Orders_Customers", new[] { "CustId" }, "dbo", "Customers", new[] { "Id" }, "CASCADE") },
            new[] { new IndexDef("IX_Orders_Date", new[] { "OrderDate" }, false) });

        var sql = Gen(S(orders), S());

        Assert.Contains("ADD CONSTRAINT \"FK_Orders_Customers\" FOREIGN KEY (\"CustId\") REFERENCES \"public\".\"Customers\" (\"Id\") ON DELETE CASCADE;", sql);
        Assert.Contains("CREATE INDEX \"IX_Orders_Date\" ON \"public\".\"Orders\" (\"OrderDate\");", sql);
        Assert.True(sql.IndexOf("CREATE TABLE") < sql.IndexOf("ADD CONSTRAINT"));
    }
}