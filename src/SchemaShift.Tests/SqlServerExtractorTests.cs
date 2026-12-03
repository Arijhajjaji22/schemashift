using SchemaShift.Core.Model;
using SchemaShift.Extractors;
using Xunit;

namespace SchemaShift.Tests;

[Trait("Category", "Integration")]
public class SqlServerExtractorTests
{
    private static string ConnectionString =>
        "Server=localhost,1433;Database=source_demo;User Id=sa;" +
        $"Password={Environment.GetEnvironmentVariable("MSSQL_SA_PASSWORD") ?? "SchemaShift_Dev1!"};" +
        "TrustServerCertificate=True";

    [Fact]
    public async Task Extrait_les_tables_et_colonnes_de_la_base_de_demo()
    {
        var schema = await new SqlServerExtractor().ExtractAsync(ConnectionString);

        Assert.Equal("mssql", schema.Dialect);
        Assert.Equal(new[] { "Customers", "Items", "Orders" },
            schema.Tables.Select(t => t.Name).OrderBy(n => n).ToArray());

        var orders = schema.Tables.Single(t => t.Name == "Orders");
        var qty = orders.Columns.Single(c => c.Name == "Qty");
        Assert.Equal(CanonicalType.Integer, qty.CanonicalType);
        Assert.False(qty.IsNullable);
        Assert.Equal(CanonicalType.Text, orders.Columns.Single(c => c.Name == "Note").CanonicalType);

        var customers = schema.Tables.Single(t => t.Name == "Customers");
        var name = customers.Columns.Single(c => c.Name == "CustName");
        Assert.Equal(CanonicalType.String, name.CanonicalType);
        Assert.Equal(100, name.Length);
        Assert.True(customers.Columns.Single(c => c.Name == "CustID").IsIdentity);

        var price = schema.Tables.Single(t => t.Name == "Items").Columns.Single(c => c.Name == "Price");
        Assert.Equal(CanonicalType.Decimal, price.CanonicalType);
        Assert.Equal(19, price.Precision);
        Assert.Equal(4, price.Scale);
    }
}