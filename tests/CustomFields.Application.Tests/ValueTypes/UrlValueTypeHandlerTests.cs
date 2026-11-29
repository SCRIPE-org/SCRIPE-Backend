using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Application.ValueTypes;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;

namespace CustomFields.Application.Tests.ValueTypes;

/// <summary>
/// Wave 3.2 Tier B Batch 1 (ruling R4 -- the wave's one genuine security
/// ruling). Mirrors TextValueTypeHandlerTests' shape for the shared concerns
/// (Descriptor, Write/Project/IsEmpty) but carries no ValidatorKind dispatch
/// tests (R1). The dangerous-scheme theory below is the load-bearing part of
/// this file: Url is the first value type whose read path emits a live
/// <c>&lt;a href&gt;</c>, so a scheme this allowlist fails to reject is
/// stored XSS, not merely a bug.
/// </summary>
public sealed class UrlValueTypeHandlerTests
{
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();

    private UrlValueTypeHandler CreateHandler() => new(_localizer);

    [Fact]
    public void Type_ShouldBeUrl() => CreateHandler().Type.Should().Be(CustomFieldValueType.Url);

    [Fact]
    public void Descriptor_ShouldMatchFrontendCatalog()
    {
        var descriptor = CreateHandler().Descriptor;

        descriptor.LabelKey.Should().Be("customField.valueTypes.url");
        descriptor.BadgeVariant.Should().Be("secondary");
        descriptor.HasPlaceholder.Should().BeTrue();
        descriptor.HasOptions.Should().BeFalse();
        descriptor.FieldConfigType.Should().Be("url");
    }

    [Theory]
    [InlineData("http://companysite.com")]
    [InlineData("https://example.com/path?query=1&x=2")]
    [InlineData("HTTPS://Example.com")] // Uri lowercases Scheme -- accepted regardless of input case.
    [InlineData("http://localhost:3000")] // deliberately NOT blocked -- R4: this is not WebhookUrlPolicy.
    public void Validate_ShouldSucceed_ForHttpAndHttpsUrls(string url)
    {
        var definition = new CustomField { ValueType = CustomFieldValueType.Url };

        var result = CreateHandler().Validate(url, definition);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(url);
    }

    /// <summary>
    /// R4 / trap #5: one test per dangerous scheme the ruling names by name.
    /// Each of these parses successfully as a syntactically valid absolute
    /// URI (Uri.TryCreate alone would let all four through) -- the allowlist
    /// step is the ONLY thing standing between a stored value and a stored-
    /// XSS payload once Url starts rendering as a live anchor. This is the
    /// one gate in the whole batch where a missing case is a vulnerability,
    /// not a bug.
    /// </summary>
    [Theory]
    [InlineData("javascript:alert(1)")]
    [InlineData("data:text/html;base64,PHNjcmlwdD5hbGVydCgxKTwvc2NyaXB0Pg==")]
    [InlineData("vbscript:msgbox(1)")]
    [InlineData("file:///etc/passwd")]
    public void Validate_Rejects_EveryDangerousScheme(string url)
    {
        var definition = new CustomField { ValueType = CustomFieldValueType.Url, Key = "website" };
        _localizer["customFields.values.urlInvalid", Arg.Any<object>()].Returns("Invalid URL");

        var result = CreateHandler().Validate(url, definition);

        result.IsSuccess.Should().BeFalse();
        result.Error!.Code.Should().Be(ErrorCodes.InvalidFormat);
    }

    // Not "dangerous" in the XSS sense, but still outside the exactly-two-
    // scheme allowlist R4 specifies -- confirms the allowlist is closed, not
    // merely a denylist of the four named schemes.
    [Theory]
    [InlineData("ftp://example.com/file")]
    [InlineData("mailto:test@example.com")]
    public void Validate_Rejects_SchemesOutsideTheAllowlist_EvenWhenNotADangerousScheme(string url)
    {
        var definition = new CustomField { ValueType = CustomFieldValueType.Url, Key = "website" };
        _localizer["customFields.values.urlInvalid", Arg.Any<object>()].Returns("Invalid URL");

        var result = CreateHandler().Validate(url, definition);

        result.IsSuccess.Should().BeFalse();
        result.Error!.Code.Should().Be(ErrorCodes.InvalidFormat);
    }

    [Theory]
    [InlineData("example.com")] // no scheme -- not an absolute URI
    [InlineData("http://")] // scheme with no authority
    [InlineData("not a url at all")]
    public void Validate_Rejects_NonAbsoluteOrUnparsableStrings(string url)
    {
        var definition = new CustomField { ValueType = CustomFieldValueType.Url, Key = "website" };
        _localizer["customFields.values.urlInvalid", Arg.Any<object>()].Returns("Invalid URL");

        var result = CreateHandler().Validate(url, definition);

        result.IsSuccess.Should().BeFalse();
        result.Error!.Code.Should().Be(ErrorCodes.InvalidFormat);
    }

    [Fact]
    public void Validate_Rejects_AUrlOver4000Characters()
    {
        var definition = new CustomField { ValueType = CustomFieldValueType.Url, Key = "website" };
        _localizer["customFields.values.urlTooLong", Arg.Any<object>()].Returns("Too long");
        var overlong = "https://example.com/" + new string('a', 4000);

        var result = CreateHandler().Validate(overlong, definition);

        result.IsSuccess.Should().BeFalse();
        result.Error!.Code.Should().Be(ErrorCodes.MaxLength);
    }

    [Fact]
    public void Validate_TrimsSurroundingWhitespace()
    {
        var definition = new CustomField { ValueType = CustomFieldValueType.Url };

        var result = CreateHandler().Validate("  https://example.com  ", definition);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be("https://example.com");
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
                "https://example.com",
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

        text.Should().Be("https://example.com");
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
                    "https://example.com",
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
            .Be("https://example.com");
    }

    [Fact]
    public void IsEmpty_ShouldBeTrue_ForNullOrWhitespace()
    {
        var handler = CreateHandler();
        handler.IsEmpty(null).Should().BeTrue();
        handler.IsEmpty("   ").Should().BeTrue();
        handler.IsEmpty("https://example.com").Should().BeFalse();
    }

    [Fact]
    public void Parse_ShouldDelegateToExtractScalar_ForAPlainString()
    {
        var (scalar, wasExtractable) = CreateHandler().Parse("https://example.com");

        wasExtractable.Should().BeTrue();
        scalar.Should().Be("https://example.com");
    }
}
