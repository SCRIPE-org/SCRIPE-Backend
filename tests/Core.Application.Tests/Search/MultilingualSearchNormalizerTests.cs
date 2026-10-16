using Core.Application.Search;

namespace Core.Application.Tests.Search;

public sealed class MultilingualSearchNormalizerTests
{
    [Theory]
    [InlineData("  CAFÉ\tNORTH  ", "cafe north")]
    [InlineData("Cafe\u0301 North", "cafe north")]
    public void English_case_accents_and_spacing_are_normalized(string input, string expected)
    {
        Assert.True(MultilingualSearchNormalizer.TryNormalize(input, out var actual));

        Assert.Equal(expected, actual.Value);
        Assert.Equal(MultilingualSearchNormalizer.CurrentProfileVersion, actual.ProfileVersion);
    }

    [Fact]
    public void Arabic_diacritics_tatweel_alef_variants_and_digits_are_normalized()
    {
        const string input = "إِسْـم ١٢٣ أحمدى";

        Assert.True(MultilingualSearchNormalizer.TryNormalize(input, out var actual));

        Assert.Equal("اسم 123 احمدى", actual.Value);
        Assert.Equal(new[] { "اسم", "123", "احمدى" }, actual.Tokens);
    }

    [Fact]
    public void Legacy_profile_preserves_existing_alef_maqsura_folding()
    {
        Assert.True(MultilingualSearchNormalizer.TryNormalize(
            "احمدى", out var legacy, MultilingualSearchNormalizer.LegacyProfileVersion));

        Assert.Equal("احمدي", legacy.Value);
        Assert.Equal(MultilingualSearchNormalizer.LegacyProfileVersion, legacy.ProfileVersion);
    }

    [Fact]
    public void Ta_marbuta_is_not_equated_with_ha()
    {
        Assert.True(MultilingualSearchNormalizer.TryNormalize("مدرسة", out var school));
        Assert.True(MultilingualSearchNormalizer.TryNormalize("مدرسه", out var schoolWithHa));

        Assert.NotEqual(school.Value, schoolWithHa.Value);
    }

    [Fact]
    public void Rejects_unicode_decomposition_that_expands_past_normalized_budget()
    {
        var input = string.Concat(Enumerable.Repeat("각", 100));
        Assert.True(input.Length < MultilingualSearchNormalizer.MaximumInputLength);

        Assert.False(MultilingualSearchNormalizer.TryNormalize(input, out _));
    }

    [Fact]
    public void Unsupported_profile_and_unbounded_queries_fail_closed()
    {
        Assert.False(MultilingualSearchNormalizer.TryNormalize("name", out _, profileVersion: 3));
        Assert.False(MultilingualSearchNormalizer.TryNormalize("\uD800", out _));
        Assert.False(MultilingualSearchNormalizer.TryNormalize(
            new string('x', MultilingualSearchNormalizer.MaximumInputLength + 1), out _));
        Assert.False(MultilingualSearchNormalizer.TryNormalize(
            string.Join(' ', Enumerable.Repeat("x", MultilingualSearchNormalizer.MaximumTokenCount + 1)), out _));
    }
}

