using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Application.ValueTypes;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;

namespace CustomFields.Application.Tests.ValueTypes;

public sealed class TextValueTypeHandlerTests
{
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();
    private TextValueTypeHandler CreateHandler() => new(_localizer);

    [Fact]
    public void Type_ShouldBeText() =>
        CreateHandler().Type.Should().Be(CustomFieldValueType.Text);

    [Fact]
    public void Descriptor_ShouldMatchFrontendCatalog()
    {
        var descriptor = CreateHandler().Descriptor;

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

        var result = CreateHandler().Validate("hello", definition);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be("hello");
    }

    // Exactly at the bound: must pass. Off-by-one here is the whole risk.
    [Fact]
    public void Validate_Accepts_AStringOfExactly4000Characters()
    {
        var definition = new CustomField { ValueType = CustomFieldValueType.Text };
        var value = new string('a', 4000);

        var result = CreateHandler().Validate(value, definition);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(value);
    }

    // One over: must return a validation Error, not throw, not pass through.
    [Fact]
    public void Validate_Rejects_AStringOf4001Characters()
    {
        var definition = new CustomField { ValueType = CustomFieldValueType.Text, Key = "bio" };
        _localizer["customFields.values.textTooLong", Arg.Any<object>()].Returns("Too long");
        var value = new string('a', 4001);

        var result = CreateHandler().Validate(value, definition);

        result.IsSuccess.Should().BeFalse();
    }

    // The rejection must be a clean validation error carrying the field key,
    // matching how NumberValueTypeHandler reports its own failures. Note: the
    // task brief's suggested name referenced "the InvalidFormat error code", but
    // ErrorCodes.MaxLength ("Field exceeds maximum length") is the more specific
    // existing code for this exact failure, so this test (and the handler) uses
    // that instead -- see the report's noted deviation.
    [Fact]
    public void Validate_Rejection_CarriesTheFieldKey_AndTheMaxLengthErrorCode()
    {
        var definition = new CustomField { ValueType = CustomFieldValueType.Text, Key = "bio" };
        _localizer["customFields.values.textTooLong", Arg.Any<object>()].Returns("Too long");
        var value = new string('a', 4001);

        var result = CreateHandler().Validate(value, definition);

        result.IsSuccess.Should().BeFalse();
        result.Error!.Code.Should().Be(ErrorCodes.MaxLength);
        _ = _localizer.Received(1)["customFields.values.textTooLong",
            Arg.Is<object>(a =>
                (string)a.GetType().GetProperty("key")!.GetValue(a)! == "bio" &&
                (int)a.GetType().GetProperty("max")!.GetValue(a)! == 4000)];
    }

    [Fact]
    public void Write_ShouldSetTextColumnOnly()
    {
        string? text = null; decimal? number = 1; bool? boolean = true; DateTime? date = DateTime.UtcNow;

        CreateHandler().Write("hello", v => text = v, v => number = v, v => boolean = v, v => date = v);

        text.Should().Be("hello");
        number.Should().BeNull();
        boolean.Should().BeNull();
        date.Should().BeNull();
    }

    [Fact]
    public void Project_ShouldReturnTextColumn()
    {
        CreateHandler().Project("hello", null, null, null).Should().Be("hello");
    }

    [Fact]
    public void IsEmpty_ShouldBeTrue_ForNullOrWhitespace()
    {
        var handler = CreateHandler();
        handler.IsEmpty(null).Should().BeTrue();
        handler.IsEmpty("   ").Should().BeTrue();
        handler.IsEmpty("x").Should().BeFalse();
    }
}
