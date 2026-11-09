using System.Text.RegularExpressions;
using CustomFields.Domain.Enums;

namespace CustomFields.Application.ValueTypes;

/// <summary>
/// Postal code pattern table and country lookup registry for <see cref="ValidatorPresets"/>.
/// </summary>
public static partial class ValidatorPresets
{
    /// <summary>
    /// The supported set of countries for which postal code patterns are validated:
    /// EG, SA, US, GB, DE, FR, CA.
    /// Note: The UAE does not use a national postal code system, so it is excluded.
    /// </summary>
    public static readonly IReadOnlyList<string> SupportedPostalCodeCountries =
    [
        "EG",
        "SA",
        "US",
        "GB",
        "DE",
        "FR",
        "CA",
    ];

    /// <summary>
    /// Comma-separated display string of <see cref="SupportedPostalCodeCountries"/> for error messaging.
    /// </summary>
    public static readonly string SupportedPostalCodeCountriesDisplay = string.Join(
        ", ",
        SupportedPostalCodeCountries
    );

    /// <summary>
    /// Egyptian postal code: exactly 5 digits.
    /// The first three digits identify the governorate and the last two the postal district.
    /// </summary>
    public static readonly Regex PostalCodeEgyptPattern = new(
        @"^\d{5}$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture,
        MatchTimeout
    );

    /// <summary>
    /// Saudi Arabian postal code: 5-digit base code, optionally extended with a hyphen and 4-digit additional number.
    /// </summary>
    public static readonly Regex PostalCodeSaudiArabiaPattern = new(
        @"^\d{5}(-\d{4})?$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture,
        MatchTimeout
    );

    /// <summary>
    /// US ZIP code: 5-digit base code, optionally extended with a hyphen and 4-digit ZIP+4 suffix.
    /// </summary>
    public static readonly Regex PostalCodeUnitedStatesPattern = new(
        @"^\d{5}(-\d{4})?$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture,
        MatchTimeout
    );

    /// <summary>
    /// UK postcode: outward code (2-4 alphanumeric chars), optional space, inward code (1 digit and 2 letters).
    /// Accepts both uppercase and lowercase input as well as the historic GIR 0AA code.
    /// </summary>
    public static readonly Regex PostalCodeUnitedKingdomPattern = new(
        @"^([Gg][Ii][Rr] 0[Aa]{2}|([A-Za-z][0-9]{1,2}|[A-Za-z][A-Ha-hJ-Yj-y][0-9]{1,2}|[A-Za-z][0-9][A-Za-z]|[A-Za-z][A-Ha-hJ-Yj-y][0-9][A-Za-z]?) ?[0-9][A-Za-z]{2})$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture,
        MatchTimeout
    );

    /// <summary>
    /// German Postleitzahl: exactly 5 digits without separators.
    /// </summary>
    public static readonly Regex PostalCodeGermanyPattern = new(
        @"^\d{5}$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture,
        MatchTimeout
    );

    /// <summary>
    /// French postal code: exactly 5 digits without separators.
    /// </summary>
    public static readonly Regex PostalCodeFrancePattern = new(
        @"^\d{5}$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture,
        MatchTimeout
    );

    /// <summary>
    /// Canadian postal code: standard A1A 1A1 format (alternating letter and digit with optional space).
    /// Omits letters D, F, I, O, Q, U to prevent visual confusion, and W, Z in the first position.
    /// </summary>
    public static readonly Regex PostalCodeCanadaPattern = new(
        @"^[ABCEGHJKLMNPRSTVXYabceghjklmnprstvxy]\d[ABCEGHJKLMNPRSTVWXYZabceghjklmnprstvwxyz] ?\d[ABCEGHJKLMNPRSTVWXYZabceghjklmnprstvwxyz]\d$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture,
        MatchTimeout
    );

    /// <summary>
    /// Maximum character length ceiling across all supported national postal code formats.
    /// </summary>
    public const int PostalCodeMaxLength = 16;

    /// <summary>
    /// Registry mapping ISO country codes to their corresponding postal code regex patterns.
    /// </summary>
    private static readonly IReadOnlyDictionary<string, Regex> PostalCodePatternsByCountry =
        new Dictionary<string, Regex>
        {
            ["EG"] = PostalCodeEgyptPattern,
            ["SA"] = PostalCodeSaudiArabiaPattern,
            ["US"] = PostalCodeUnitedStatesPattern,
            ["GB"] = PostalCodeUnitedKingdomPattern,
            ["DE"] = PostalCodeGermanyPattern,
            ["FR"] = PostalCodeFrancePattern,
            ["CA"] = PostalCodeCanadaPattern,
        };

    /// <summary>
    /// Attempts to retrieve the postal code validation regex pattern for a given ISO country code.
    /// Normalizes casing and whitespace before lookup.
    /// </summary>
    /// <param name="countryParam">The ISO 3166-1 alpha-2 country code.</param>
    /// <param name="pattern">The resolved regex pattern, or null if unsupported.</param>
    /// <returns>True if a pattern was found for the country code; otherwise false.</returns>
    public static bool TryGetPostalCodePattern(string? countryParam, out Regex? pattern) =>
        PostalCodePatternsByCountry.TryGetValue(
            (countryParam ?? string.Empty).Trim().ToUpperInvariant(),
            out pattern
        );
}
