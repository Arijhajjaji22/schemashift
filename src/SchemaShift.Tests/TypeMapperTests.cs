using SchemaShift.Core.Model;
using SchemaShift.Core.Types;
using Xunit;

namespace SchemaShift.Tests;

public class TypeMapperTests
{
    [Theory]
    [InlineData("int", null, CanonicalType.Integer)]
    [InlineData("bit", null, CanonicalType.Boolean)]
    [InlineData("nvarchar", 50, CanonicalType.String)]
    [InlineData("nvarchar", -1, CanonicalType.Text)]
    [InlineData("datetime2", null, CanonicalType.DateTime)]
    [InlineData("uniqueidentifier", null, CanonicalType.Guid)]
    [InlineData("money", null, CanonicalType.Decimal)]
    [InlineData("INT", null, CanonicalType.Integer)]
    [InlineData("typebizarre", null, CanonicalType.Unknown)]
    public void SqlServer_vers_canonique(string native, int? len, CanonicalType expected)
        => Assert.Equal(expected, SqlServerTypeMapper.ToCanonical(native, len));
}