using Core.Application.Search;

namespace Core.Application.Tests.Search;

public sealed class ContactSearchNormalizerTests
{
    [Fact]
    public void Email_normalizes_only_the_idn_domain_and_preserves_local_part_semantics()
    {
        Assert.True(
            ContactSearchNormalizer.TryNormalizeEmail("First.Last+Tag@BÜCHER.DE", out var email)
        );

        Assert.Equal(ContactSearchNormalizer.CurrentEmailProfileVersion, email.ProfileVersion);
        Assert.Equal("First.Last+Tag@xn--bcher-kva.de", email.SearchKey);
        Assert.Equal("First.Last+Tag@bücher.de", email.UnicodeSearchKey);
        Assert.True(
            ContactSearchNormalizer.TryNormalizeEmail(
                "first.last+tag@bücher.de",
                out var differentLocal
            )
        );
        Assert.NotEqual(email.SearchKey, differentLocal.SearchKey);
    }

    [Fact]
    public void Email_idna_aliases_do_not_collapse_distinct_sharp_s_and_double_s_domains()
    {
        Assert.True(ContactSearchNormalizer.TryNormalizeEmail("user@faß.de", out var sharpS));
        Assert.True(ContactSearchNormalizer.TryNormalizeEmail("user@fass.de", out var doubleS));

        Assert.Equal("user@xn--fa-hia.de", sharpS.SearchKey);
        Assert.Equal("user@faß.de", sharpS.UnicodeSearchKey);
        Assert.Equal("user@fass.de", doubleS.SearchKey);
        Assert.Equal("user@fass.de", doubleS.UnicodeSearchKey);
        Assert.NotEqual(sharpS.SearchKey, doubleS.SearchKey);
    }

    [Fact]
    public void Email_preserves_unicode_local_part_without_claiming_canonical_identity()
    {
        Assert.True(ContactSearchNormalizer.TryNormalizeEmail("Café@BÜCHER.DE", out var email));

        Assert.Equal("Café@xn--bcher-kva.de", email.SearchKey);
        Assert.True(
            ContactSearchNormalizer.TryNormalizeEmail("Cafe\u0301@bücher.de", out var decomposed)
        );
        Assert.NotEqual(email.SearchKey, decomposed.SearchKey);
    }

    [Theory]
    [InlineData("user@gmail.com", "user@gmail.com")]
    [InlineData("user+tag@example.com", "user+tag@example.com")]
    public void Email_does_not_rewrite_provider_specific_aliases(string input, string expected)
    {
        Assert.True(ContactSearchNormalizer.TryNormalizeEmail(input, out var email));

        Assert.Equal(expected, email.SearchKey);
    }

    [Theory]
    [InlineData("user@example.com ")]
    [InlineData(" user@example.com")]
    [InlineData("user@@example.com")]
    [InlineData("user..name@example.com")]
    [InlineData("user@-example.com")]
    [InlineData("user@exa_mple.com")]
    [InlineData("user@bücher..de")]
    [InlineData("user@example.com\nattacker@example.com")]
    public void Email_rejects_malformed_or_ambiguous_values(string input)
    {
        Assert.False(ContactSearchNormalizer.TryNormalizeEmail(input, out _));
    }

    [Fact]
    public void Phone_without_region_is_explicitly_unresolved_and_has_no_search_key()
    {
        var result = ContactSearchNormalizer.NormalizePhone("٠١٠-١٢٣٤-٥٦٧٨", null);

        Assert.Equal(PhoneSearchNormalizationStatus.RegionRequired, result.Status);
        Assert.Null(result.SearchKey);
        Assert.Null(result.E164);
    }

    [Fact]
    public void Phone_with_explicit_region_uses_region_scoped_digits_without_claiming_e164()
    {
        var result = ContactSearchNormalizer.NormalizePhone("+٢٠ (١٠) ١٢٣٤-٥٦٧٨", "eg");

        Assert.Equal(PhoneSearchNormalizationStatus.RegionScopedDigits, result.Status);
        Assert.Equal("EG", result.RegionCode);
        Assert.Equal("EG:+201012345678", result.SearchKey);
        Assert.Null(result.E164);
    }

    [Theory]
    [InlineData("+1-202-555-0100", "US", "US:+12025550100")]
    [InlineData("202.555.0100", "US", "US:2025550100")]
    public void Phone_formatting_and_unicode_decimal_digits_have_bounded_exact_keys(
        string input,
        string region,
        string expectedKey
    )
    {
        var result = ContactSearchNormalizer.NormalizePhone(input, region);

        Assert.Equal(PhoneSearchNormalizationStatus.RegionScopedDigits, result.Status);
        Assert.Equal(expectedKey, result.SearchKey);
        Assert.Null(result.E164);
    }

    [Theory]
    [InlineData("+1 800 FLOWERS", "US")]
    [InlineData("123456", "not-a-region")]
    [InlineData("123456", "en-US")]
    [InlineData("123456", "Egypt")]
    [InlineData("123456789012345678901234567890123", "US")]
    [InlineData("---", "US")]
    public void Phone_rejects_unsupported_or_unbounded_values(string input, string? region)
    {
        var result = ContactSearchNormalizer.NormalizePhone(input, region);

        Assert.Equal(PhoneSearchNormalizationStatus.Invalid, result.Status);
        Assert.Null(result.SearchKey);
    }
}
