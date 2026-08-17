using Core.Application.Common;
using CustomFields.Application.ValueTypes;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;

namespace CustomFields.Application.Tests.ValueTypes;

public sealed class TextValueTypeHandlerTests
{
    private readonly TextValueTypeHandler _handler = new();

    [Fact]
    public void Type_ShouldBeText() => _handler.Type.Should().Be(CustomFieldValueType.Text);

    [Fact]
    public void Descriptor_ShouldMatchFrontendCatalog()
    {
        var descriptor = _handler.Descriptor;

        descriptor.LabelKey.Should().Be("customField.valueTypes.text");
        descriptor.BadgeVariant.Should().Be("secondary");
        descriptor.HasPlaceholder.Should().BeTrue();
        descriptor.HasOptions.Should().BeFalse();
        descriptor.FieldConfigType.Should().Be("text");
    }

    [Fact]
    public void Validate_ShouldSucceed_ForAnyNonNullScalar()
    {
        var definition = new CustomField { ValueType = CustomFieldValueType.Text };

        var result = _handler.Validate("hello", definition);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be("hello");
    }

    [Fact]
    public void Write_ShouldSetTextColumnOnly()
    {
        string? text = null; decimal? number = 1; bool? boolean = true; DateTime? date = DateTime.UtcNow;

        _handler.Write("hello", v => text = v, v => number = v, v => boolean = v, v => date = v);

        text.Should().Be("hello");
        number.Should().BeNull();
        boolean.Should().BeNull();
        date.Should().BeNull();
    }

    [Fact]
    public void Project_ShouldReturnTextColumn()
    {
        _handler.Project("hello", null, null, null).Should().Be("hello");
    }

    [Fact]
    public void IsEmpty_ShouldBeTrue_ForNullOrWhitespace()
    {
        _handler.IsEmpty(null).Should().BeTrue();
        _handler.IsEmpty("   ").Should().BeTrue();
        _handler.IsEmpty("x").Should().BeFalse();
    }
}
