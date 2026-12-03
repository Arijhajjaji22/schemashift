using SchemaShift.Core.Model;
using SchemaShift.Core.Types;
using Xunit;

namespace SchemaShift.Tests;

public class PostgresTypeMapperTests
{
    [Theory]
    [InlineData("int2", CanonicalType.SmallInt)]
    [InlineData("int4", CanonicalType.Integer)]
    [InlineData("int8", CanonicalType.BigInt)]
    [InlineData("numeric", CanonicalType.Decimal)]
    [InlineData("float4", CanonicalType.Float)]
    [InlineData("float8", CanonicalType.Float)]
    [InlineData("bool", CanonicalType.Boolean)]
    [InlineData("varchar", CanonicalType.String)]
    [InlineData("bpchar", CanonicalType.String)]
    [InlineData("text", CanonicalType.Text)]
    [InlineData("date", CanonicalType.Date)]
    [InlineData("timestamp", CanonicalType.DateTime)]
    [InlineData("timestamptz", CanonicalType.DateTimeTz)]
    [InlineData("uuid", CanonicalType.Guid)]
    [InlineData("bytea", CanonicalType.Binary)]
    [InlineData("jsonb", CanonicalType.Json)]
    public void Convertit_les_types_PostgreSQL(string native, CanonicalType expected)
        => Assert.Equal(expected, PostgresTypeMapper.ToCanonical(native));

    [Fact]
    public void Les_types_inconnus_donnent_Unknown()
    {
        Assert.Equal(CanonicalType.Unknown, PostgresTypeMapper.ToCanonical("geometry"));
        Assert.Equal(CanonicalType.Unknown, PostgresTypeMapper.ToCanonical("_int4"));
    }
}