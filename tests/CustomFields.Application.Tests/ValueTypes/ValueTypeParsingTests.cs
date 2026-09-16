using System.Text.Json;
using CustomFields.Application.ValueTypes;

namespace CustomFields.Application.Tests.ValueTypes;

public sealed class ValueTypeParsingTests
{
    [Fact]
    public void ExtractScalar_ShouldReturn_NullTrue_ForNullInput()
    {
        var (scalar, wasExtractable) = ValueTypeParsing.ExtractScalar(null);

        scalar.Should().BeNull();
        wasExtractable.Should().BeTrue();
    }

    [Fact]
    public void ExtractScalar_ShouldReturn_NullTrue_ForJsonNull()
    {
        var element = JsonDocument.Parse("null").RootElement;

        var (scalar, wasExtractable) = ValueTypeParsing.ExtractScalar(element);

        scalar.Should().BeNull();
        wasExtractable.Should().BeTrue();
    }

    [Fact]
    public void ExtractScalar_ShouldReturn_StringTrue_ForJsonString()
    {
        var element = JsonDocument.Parse("\"hello\"").RootElement;

        var (scalar, wasExtractable) = ValueTypeParsing.ExtractScalar(element);

        scalar.Should().Be("hello");
        wasExtractable.Should().BeTrue();
    }

    [Fact]
    public void ExtractScalar_ShouldReturn_NumberTrue_ForJsonNumber()
    {
        var element = JsonDocument.Parse("42.5").RootElement;

        var (scalar, wasExtractable) = ValueTypeParsing.ExtractScalar(element);

        scalar.Should().Be(42.5m);
        wasExtractable.Should().BeTrue();
    }

    [Fact]
    public void ExtractScalar_ShouldReturn_TrueTrue_ForJsonTrue()
    {
        var element = JsonDocument.Parse("true").RootElement;

        var (scalar, wasExtractable) = ValueTypeParsing.ExtractScalar(element);

        scalar.Should().Be(true);
        wasExtractable.Should().BeTrue();
    }

    [Fact]
    public void ExtractScalar_ShouldReturn_FalseTrue_ForJsonFalse()
    {
        var element = JsonDocument.Parse("false").RootElement;

        var (scalar, wasExtractable) = ValueTypeParsing.ExtractScalar(element);

        scalar.Should().Be(false);
        wasExtractable.Should().BeTrue();
    }

    [Fact]
    public void ExtractScalar_ShouldReturn_NullFalse_ForJsonArray()
    {
        var element = JsonDocument.Parse("[1, 2, 3]").RootElement;

        var (scalar, wasExtractable) = ValueTypeParsing.ExtractScalar(element);

        scalar.Should().BeNull();
        wasExtractable.Should().BeFalse();
    }

    [Fact]
    public void ExtractScalar_ShouldReturn_NullFalse_ForJsonObject()
    {
        var element = JsonDocument.Parse("{\"key\": \"value\"}").RootElement;

        var (scalar, wasExtractable) = ValueTypeParsing.ExtractScalar(element);

        scalar.Should().BeNull();
        wasExtractable.Should().BeFalse();
    }

    [Fact]
    public void ExtractScalar_ShouldReturn_ValueTrue_ForNonJsonElementClrValue()
    {
        var (scalar, wasExtractable) = ValueTypeParsing.ExtractScalar("hello");

        scalar.Should().Be("hello");
        wasExtractable.Should().BeTrue();
    }

    [Fact]
    public void ExtractScalar_ShouldReturn_NullFalse_ForJsonNumberOutOfDecimalRange()
    {
        // Parse a number larger than decimal.MaxValue
        var json = decimal.MaxValue.ToString() + "0"; // Make it out of range
        var element = JsonDocument.Parse(json).RootElement;

        var (scalar, wasExtractable) = ValueTypeParsing.ExtractScalar(element);

        scalar.Should().BeNull();
        wasExtractable.Should().BeFalse();
    }
}
