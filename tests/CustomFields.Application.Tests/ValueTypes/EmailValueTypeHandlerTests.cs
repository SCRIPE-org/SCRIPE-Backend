using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Application.ValueTypes;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;

namespace CustomFields.Application.Tests.ValueTypes;

/// <summary>
/// Wave 3.2 Tier B Batch 1 (ruling R1). Mirrors TextValueTypeHandlerTests'
/// shape for the shared concerns (Descriptor, Write/Project/IsEmpty) but
/// carries no ValidatorKind dispatch tests -- R1: Email carries no
/// ValidatorKind this wave.
/// </summary>
public sealed class EmailValueTypeHandlerTests
{
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();

    private EmailValueTypeHandler CreateHandler() => new(_localizer);

    [Fact]
    public void Type_ShouldBeEmail() =>
        CreateHandler().Type.Should().Be(CustomFieldValueType.Email);

    [Fact]
    public void Descriptor_ShouldMatchFrontendCatalog()
    {
        var descriptor = CreateHandler().Descriptor;

        descriptor.LabelKey.Should().Be("customField.valueTypes.email");
        descriptor.BadgeVariant.Should().Be("secondary");
        descriptor.HasPlaceholder.Should().BeTrue();
        descriptor.HasOptions.Should().BeFalse();
        descriptor.FieldConfigType.Should().Be("email");
    }

    [Theory]
    [InlineData("user@example.com")]
    [InlineData("first.last@sub.example.co.uk")]
    [InlineData("user+tag@example.com")]
    [InlineData("user_name@example-domain.com")]
    public void Validate_ShouldSucceed_ForWellFormedAddresses(string email)
    {
        var definition = new CustomField { ValueType = CustomFieldValueType.Email };

        var result = CreateHandler().Validate(email, definition);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(email);
    }

    // Structural parsing (MailAddress), not regex -- this is the exact case a
    // naive regex often gets wrong (double dot) and MailAddress correctly
    // rejects.
    [Theory]
    [InlineData("not-an-email")]
    [InlineData("missing-at-sign.com")]
    [InlineData("@no-local-part.com")]
    [InlineData("no-domain@")]
    [InlineData("double..dot@example.com")]
    [InlineData("user@@example.com")]
    public void Validate_Rejects_MalformedAddresses(string email)
    {
        var definition = new CustomField
        {
            ValueType = CustomFieldValueType.Email,
            Key = "contactEmail",
        };
        _localizer["customFields.values.emailInvalid", Arg.Any<object>()].Returns("Invalid email");

        var result = CreateHandler().Validate(email, definition);

        result.IsSuccess.Should().BeFalse();
        result.Error!.Code.Should().Be(ErrorCodes.InvalidEmail);
    }

    // MailAddress parses "Display Name <foo@bar.com>" successfully, but a
    // plain Email custom field has no display-name concept -- Address would
    // differ from what was submitted, so this must be rejected, not silently
    // reduced to the bare address.
    [Fact]
    public void Validate_Rejects_ADisplayNameWrapper()
    {
        var definition = new CustomField
        {
            ValueType = CustomFieldValueType.Email,
            Key = "contactEmail",
        };
        _localizer["customFields.values.emailInvalid", Arg.Any<object>()].Returns("Invalid email");

        var result = CreateHandler().Validate("Jane Doe <jane@example.com>", definition);

        result.IsSuccess.Should().BeFalse();
        result.Error!.Code.Should().Be(ErrorCodes.InvalidEmail);
    }

    // Stored exactly as submitted after trimming -- no lowercasing.
    [Fact]
    public void Validate_TrimsSurroundingWhitespace_ButDoesNotChangeCase()
    {
        var definition = new CustomField { ValueType = CustomFieldValueType.Email };

        var result = CreateHandler().Validate("  User.Name@Example.COM  ", definition);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be("User.Name@Example.COM");
    }

    [Fact]
    public void Validate_Rejects_AnAddressOver4000Characters()
    {
        var definition = new CustomField
        {
            ValueType = CustomFieldValueType.Email,
            Key = "contactEmail",
        };
        _localizer["customFields.values.emailTooLong", Arg.Any<object>()].Returns("Too long");
        var overlong = "\"" + new string('a', 3990) + "\"@example.com";

        var result = CreateHandler().Validate(overlong, definition);

        result.IsSuccess.Should().BeFalse();
        result.Error!.Code.Should().Be(ErrorCodes.MaxLength);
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
                "user@example.com",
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

        text.Should().Be("user@example.com");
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
                    "user@example.com",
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
            .Be("user@example.com");
    }

    [Fact]
    public void IsEmpty_ShouldBeTrue_ForNullOrWhitespace()
    {
        var handler = CreateHandler();
        handler.IsEmpty(null).Should().BeTrue();
        handler.IsEmpty("   ").Should().BeTrue();
        handler.IsEmpty("user@example.com").Should().BeFalse();
    }

    [Fact]
    public void Parse_ShouldDelegateToExtractScalar_ForAPlainString()
    {
        var (scalar, wasExtractable) = CreateHandler().Parse("user@example.com");

        wasExtractable.Should().BeTrue();
        scalar.Should().Be("user@example.com");
    }
}
