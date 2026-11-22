using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Application.ValueTypes;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;

namespace CustomFields.Application.Tests.ValueTypes;

/// <summary>
/// Wave 3.2 Tier B Batch 1 (ruling R3). Mirrors TextValueTypeHandlerTests'
/// shape for the shared concerns (Descriptor, Write/Project/IsEmpty) but
/// carries no ValidatorKind dispatch tests (R1). Exercises the hand-rolled
/// E.164 grammar check directly -- no regex, no phone-parsing library (trap
/// #6) -- with boundary cases at 7/8 and 15/16 digits, the two off-by-one
/// risks in a "min/max digit count" check.
/// </summary>
public sealed class PhoneValueTypeHandlerTests
{
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();

    private PhoneValueTypeHandler CreateHandler() => new(_localizer);

    [Fact]
    public void Type_ShouldBePhone() =>
        CreateHandler().Type.Should().Be(CustomFieldValueType.Phone);

    [Fact]
    public void Descriptor_ShouldMatchFrontendCatalog()
    {
        var descriptor = CreateHandler().Descriptor;

        descriptor.LabelKey.Should().Be("customField.valueTypes.phone");
        descriptor.BadgeVariant.Should().Be("secondary");
        descriptor.HasPlaceholder.Should().BeTrue();
        descriptor.HasOptions.Should().BeFalse();
        descriptor.FieldConfigType.Should().Be("tel");
    }

    [Theory]
    [InlineData("+12025551234")] // NANP, 10 digits
    [InlineData("+201001234567")] // Egypt, 12 digits
    [InlineData("+971501234567")] // UAE, 12 digits
    [InlineData("+9665012345")] // exactly 10 digits total (well within bounds)
    public void Validate_ShouldSucceed_ForWellFormedE164Numbers(string phone)
    {
        var definition = new CustomField { ValueType = CustomFieldValueType.Phone };

        var result = CreateHandler().Validate(phone, definition);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(phone);
    }

    // Exactly at the lower bound (8 digits): must pass.
    [Fact]
    public void Validate_Accepts_ExactlyEightDigits()
    {
        var definition = new CustomField { ValueType = CustomFieldValueType.Phone };

        var result = CreateHandler().Validate("+12345678", definition);

        result.IsSuccess.Should().BeTrue();
    }

    // One under the lower bound (7 digits): must be rejected.
    [Fact]
    public void Validate_Rejects_SevenDigits()
    {
        var definition = new CustomField { ValueType = CustomFieldValueType.Phone, Key = "phone" };
        _localizer["customFields.values.phoneInvalid", Arg.Any<object>()].Returns("Invalid phone");

        var result = CreateHandler().Validate("+1234567", definition);

        result.IsSuccess.Should().BeFalse();
        result.Error!.Code.Should().Be(ErrorCodes.InvalidFormat);
    }

    // Exactly at the upper bound (15 digits): must pass.
    [Fact]
    public void Validate_Accepts_ExactlyFifteenDigits()
    {
        var definition = new CustomField { ValueType = CustomFieldValueType.Phone };

        var result = CreateHandler().Validate("+123456789012345", definition);

        result.IsSuccess.Should().BeTrue();
    }

    // One over the upper bound (16 digits): must be rejected.
    [Fact]
    public void Validate_Rejects_SixteenDigits()
    {
        var definition = new CustomField { ValueType = CustomFieldValueType.Phone, Key = "phone" };
        _localizer["customFields.values.phoneInvalid", Arg.Any<object>()].Returns("Invalid phone");

        var result = CreateHandler().Validate("+1234567890123456", definition);

        result.IsSuccess.Should().BeFalse();
        result.Error!.Code.Should().Be(ErrorCodes.InvalidFormat);
    }

    [Theory]
    [InlineData("12025551234")] // missing leading '+'
    [InlineData("+02025551234")] // leading digit after '+' is '0'
    [InlineData("+1202555abcd")] // non-digit characters
    [InlineData("+1 202 555 1234")] // spaces -- not canonical E.164
    [InlineData("+1-202-555-1234")] // dashes -- not canonical E.164
    [InlineData("++12025551234")] // doubled plus
    [InlineData("+")] // plus with nothing after it
    public void Validate_Rejects_NonE164Grammar(string phone)
    {
        var definition = new CustomField { ValueType = CustomFieldValueType.Phone, Key = "phone" };
        _localizer["customFields.values.phoneInvalid", Arg.Any<object>()].Returns("Invalid phone");

        var result = CreateHandler().Validate(phone, definition);

        result.IsSuccess.Should().BeFalse();
        result.Error!.Code.Should().Be(ErrorCodes.InvalidFormat);
    }

    // R3's accepted asymmetry: this handler validates SHAPE only, not real-
    // world assignability. A shape-valid but never-assigned number is
    // accepted here by design -- the frontend's libphonenumber check is what
    // catches assignability, not this server-side grammar check.
    [Fact]
    public void Validate_Accepts_AShapeValidButUnassignedNumber()
    {
        var definition = new CustomField { ValueType = CustomFieldValueType.Phone };

        var result = CreateHandler().Validate("+10000000000", definition);

        result.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void Validate_TrimsSurroundingWhitespace()
    {
        var definition = new CustomField { ValueType = CustomFieldValueType.Phone };

        var result = CreateHandler().Validate("  +12025551234  ", definition);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be("+12025551234");
    }

    [Fact]
    public void Write_ShouldSetTextColumnOnly()
    {
        string? text = null;
        decimal? number = 1;
        bool? boolean = true;
        DateTime? date = DateTime.UtcNow;
        DateOnly? dateOnly = new(2020, 1, 1);
        string? timeZoneId = "sentinel";
        string? longText = "sentinel";
        string? currencyCode = "sentinel";

        CreateHandler()
            .Write(
                "+12025551234",
                new ValueColumnWriter(
                    v => text = v,
                    v => number = v,
                    v => boolean = v,
                    v => date = v,
                    v => dateOnly = v,
                    v => timeZoneId = v,
                    v => longText = v,
                    v => currencyCode = v,
                    _ => { },
                    _ => { }
                )
            );

        text.Should().Be("+12025551234");
        number.Should().BeNull();
        boolean.Should().BeNull();
        date.Should().BeNull();
        dateOnly.Should().BeNull();
        timeZoneId.Should().BeNull();
        longText.Should().BeNull();
        currencyCode.Should().Be("sentinel");
    }

    [Fact]
    public void Project_ShouldReturnTextColumn()
    {
        CreateHandler()
            .Project(
                new ValueColumnReader(
                    "+12025551234",
                    null,
                    null,
                    null,
                    null,
                    null,
                    null,
                    null,
                    null,
                    null
                )
            )
            .Should()
            .Be("+12025551234");
    }

    [Fact]
    public void IsEmpty_ShouldBeTrue_ForNullOrWhitespace()
    {
        var handler = CreateHandler();
        handler.IsEmpty(null).Should().BeTrue();
        handler.IsEmpty("   ").Should().BeTrue();
        handler.IsEmpty("+12025551234").Should().BeFalse();
    }

    [Fact]
    public void Parse_ShouldDelegateToExtractScalar_ForAPlainString()
    {
        var (scalar, wasExtractable) = CreateHandler().Parse("+12025551234");

        wasExtractable.Should().BeTrue();
        scalar.Should().Be("+12025551234");
    }
}
