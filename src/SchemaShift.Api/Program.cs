using SchemaShift.Core.Ddl;
using SchemaShift.Core.Diff;
using SchemaShift.Core.Model;
using System.Text.Json.Serialization;
var builder = WebApplication.CreateBuilder(args);
builder.Services.ConfigureHttpJsonOptions(o =>
    o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddCors(o => o.AddDefaultPolicy(p =>
    p.WithOrigins("http://localhost:4200").AllowAnyHeader().AllowAnyMethod()));

var app = builder.Build();
app.UseCors();

app.MapGet("/api/health", () => Results.Ok(new { status = "ok" }));

// Schémas de démonstration (en attendant les vraies bases)
static Column C(string n, CanonicalType t, bool nullable = false, int? len = null, bool id = false)
    => new(n, t, "x", Length: len, IsNullable: nullable, IsIdentity: id);

static DatabaseSchema Source() => new("mssql", "demo", new[]
{
    new Table("dbo", "Customers",
        new[] { C("CustID", CanonicalType.Integer, id: true), C("Email", CanonicalType.String, len: 150),
                C("Notes", CanonicalType.Text, nullable: true) },
        new[] { "CustID" }, new List<ForeignKey>(), new List<IndexDef>()),
    new Table("dbo", "AuditLog",
        new[] { C("Id", CanonicalType.Integer, id: true), C("Message", CanonicalType.String, len: 200) },
        new[] { "Id" }, new List<ForeignKey>(), new List<IndexDef>()),
});

static DatabaseSchema Target() => new("pg", "demo", new[]
{
    new Table("public", "Customers",
        new[] { C("CustID", CanonicalType.Integer, id: true), C("Email", CanonicalType.String, len: 100) },
        new[] { "CustID" }, new List<ForeignKey>(), new List<IndexDef>()),
});

app.MapGet("/api/demo/diff", () =>
    Results.Ok(SchemaDiffEngine.Compare(Source(), Target())));

app.MapGet("/api/demo/script", () =>
{
    var s = Source(); var t = Target();
    var sql = PostgresDdlGenerator.Generate(SchemaDiffEngine.Compare(s, t), s, t);
    return Results.Text(sql, "text/plain; charset=utf-8");
});

app.Run();