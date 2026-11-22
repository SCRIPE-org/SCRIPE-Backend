using System.Globalization;
using System.Text;

namespace Core.Application.Search;

/// <summary>
/// Produces conservative, versioned search keys for contact values without changing the stored
/// display value or asserting that two values identify the same person.
/// </summary>
/// <remarks>
/// Returned keys remain personal data. Owning modules must apply tenant, permission and
/// field-visibility rules before persisting, comparing or returning them; this helper performs no
/// authorization, uniqueness, ownership or deduplication checks.
/// </remarks>
public static class ContactSearchNormalizer
{
    /// <summary>Version of the conservative email search-key rules.</summary>
    public const int CurrentEmailProfileVersion = 1;

    /// <summary>Version of the region-scoped phone digit-key rules.</summary>
    public const int CurrentPhoneProfileVersion = 1;

    /// <summary>Maximum accepted email input length in UTF-16 code units.</summary>
    public const int MaximumEmailLength = 320;

    /// <summary>Maximum accepted phone input length in UTF-16 code units.</summary>
    public const int MaximumPhoneLength = 64;

    /// <summary>Maximum decimal digits accepted in one phone search value.</summary>
    public const int MaximumPhoneDigits = 32;

    /// <summary>
    /// Builds an email search key by preserving the local part exactly and converting only the
    /// domain to lower-case IDNA ASCII. It intentionally does not fold local-part case, rewrite
    /// dots or plus tags, or modify the caller's canonical/display value. The result is sensitive
    /// personal data and is not proof of mailbox ownership.
    /// </summary>
    /// <param name="input">The stored or entered email value to derive a search key from.</param>
    /// <param name="normalized">The versioned search key when the input is supported.</param>
    /// <returns><see langword="true"/> when a bounded, unambiguous key was produced.</returns>
    public static bool TryNormalizeEmail(string? input, out NormalizedSearchEmail normalized)
    {
        normalized = default;
        if (
            string.IsNullOrEmpty(input)
            || input.Length > MaximumEmailLength
            || !string.Equals(input, input.Trim(), StringComparison.Ordinal)
        )
        {
            return false;
        }

        var separator = input.IndexOf('@');
        if (separator <= 0 || separator != input.LastIndexOf('@') || separator == input.Length - 1)
        {
            return false;
        }

        var localPart = input[..separator];
        var domain = input[(separator + 1)..];
        if (!IsSupportedLocalPart(localPart))
        {
            return false;
        }

        string asciiDomain;
        string unicodeDomain;
        try
        {
            var idn = new IdnMapping();
            asciiDomain = idn.GetAscii(domain).ToLowerInvariant();
            unicodeDomain = idn.GetUnicode(asciiDomain).ToLowerInvariant();
        }
        catch (ArgumentException)
        {
            return false;
        }

        if (
            asciiDomain.Length is 0 or > 253
            || asciiDomain[^1] == '.'
            || asciiDomain
                .Split('.')
                .Any(label =>
                    label.Length is 0 or > 63
                    || label[0] == '-'
                    || label[^1] == '-'
                    || label.Any(character =>
                        !char.IsAsciiLetterOrDigit(character) && character != '-'
                    )
                )
        )
        {
            return false;
        }

        normalized = new NormalizedSearchEmail(
            CurrentEmailProfileVersion,
            localPart + "@" + asciiDomain,
            localPart + "@" + unicodeDomain
        );
        return true;
    }

    /// <summary>
    /// Produces an exact, region-scoped digit key for a phone value. This deliberately does not
    /// infer a country code or claim E.164 validity; values without an explicit valid ISO region
    /// remain unresolved and cannot be used as a search key. The result is sensitive personal data
    /// and is not proof of phone ownership or a validated E.164 number.
    /// </summary>
    /// <param name="input">The phone value whose formatting should be reduced to decimal digits.</param>
    /// <param name="regionCode">An explicit ISO 3166-1 alpha-2 region, or <see langword="null"/>.</param>
    /// <returns>A bounded search result, including an explicit unresolved or invalid state.</returns>
    public static NormalizedSearchPhone NormalizePhone(string? input, string? regionCode)
    {
        if (string.IsNullOrEmpty(input) || input.Length > MaximumPhoneLength)
        {
            return NormalizedSearchPhone.Invalid;
        }

        string? region = null;
        if (!string.IsNullOrWhiteSpace(regionCode))
        {
            var candidateRegion = regionCode.Trim();
            if (
                candidateRegion.Length != 2
                || !char.IsAsciiLetter(candidateRegion[0])
                || !char.IsAsciiLetter(candidateRegion[1])
            )
            {
                return NormalizedSearchPhone.Invalid;
            }

            try
            {
                region = new RegionInfo(candidateRegion).TwoLetterISORegionName.ToUpperInvariant();
            }
            catch (ArgumentException)
            {
                return NormalizedSearchPhone.Invalid;
            }
        }

        var digits = new StringBuilder(input.Length);
        var hasSignificantCharacter = false;
        var hasInternationalPrefix = false;
        foreach (var rune in input.EnumerateRunes())
        {
            if (Rune.GetUnicodeCategory(rune) == UnicodeCategory.Surrogate)
            {
                return NormalizedSearchPhone.Invalid;
            }

            if (Rune.GetUnicodeCategory(rune) == UnicodeCategory.DecimalDigitNumber)
            {
                var digit = (int)Rune.GetNumericValue(rune);
                if (digit is < 0 or > 9 || digits.Length >= MaximumPhoneDigits)
                {
                    return NormalizedSearchPhone.Invalid;
                }

                digits.Append((char)('0' + digit));
                hasSignificantCharacter = true;
                continue;
            }

            if (Rune.IsWhiteSpace(rune) || rune.Value is '-' or '(' or ')' or '.' or '/')
            {
                continue;
            }

            if (
                rune.Value == '+'
                && !hasSignificantCharacter
                && digits.Length == 0
                && !hasInternationalPrefix
            )
            {
                hasInternationalPrefix = true;
                continue;
            }

            return NormalizedSearchPhone.Invalid;
        }

        if (digits.Length == 0)
        {
            return NormalizedSearchPhone.Invalid;
        }

        if (region is null)
        {
            return new NormalizedSearchPhone(
                CurrentPhoneProfileVersion,
                PhoneSearchNormalizationStatus.RegionRequired,
                null,
                null,
                null
            );
        }

        var internationalPrefix = hasInternationalPrefix ? "+" : string.Empty;
        return new NormalizedSearchPhone(
            CurrentPhoneProfileVersion,
            PhoneSearchNormalizationStatus.RegionScopedDigits,
            region,
            $"{region}:{internationalPrefix}{digits}",
            null
        );
    }

    private static bool IsSupportedLocalPart(string localPart)
    {
        if (
            localPart.Length is 0 or > 64
            || localPart[0] == '.'
            || localPart[^1] == '.'
            || localPart.Contains("..", StringComparison.Ordinal)
        )
        {
            return false;
        }

        foreach (var rune in localPart.EnumerateRunes())
        {
            var category = Rune.GetUnicodeCategory(rune);
            if (
                Rune.IsLetterOrDigit(rune)
                || category
                    is UnicodeCategory.NonSpacingMark
                        or UnicodeCategory.SpacingCombiningMark
                || rune.Value is '.' or '_' or '%' or '+' or '-'
            )
            {
                continue;
            }

            return false;
        }

        return true;
    }
}

/// <summary>A versioned, conservative email search key; it is not a verified mailbox identity.</summary>
/// <param name="ProfileVersion">The normalization rules used to produce the key.</param>
/// <param name="SearchKey">The unchanged local part joined to a lower-case IDNA ASCII domain.</param>
/// <param name="UnicodeSearchKey">The unchanged local part joined to the equivalent lower-case Unicode domain; a query alias, not an identity key.</param>
public readonly record struct NormalizedSearchEmail(
    int ProfileVersion,
    string SearchKey,
    string UnicodeSearchKey
);

/// <summary>Describes whether a phone value is safe to use as an exact region-scoped search key.</summary>
public enum PhoneSearchNormalizationStatus
{
    /// <summary>The input contains unsupported characters or exceeds its size limits.</summary>
    Invalid = 0,

    /// <summary>No explicit region was supplied, so the digits cannot be searched safely.</summary>
    RegionRequired = 1,

    /// <summary>An explicit region scopes the formatting-only digit key; E.164 remains unverified.</summary>
    RegionScopedDigits = 2,
}

/// <summary>A versioned phone search result that keeps unresolved values out of searchable keys.</summary>
/// <param name="ProfileVersion">The normalization rules used to produce the result.</param>
/// <param name="Status">Whether the result is invalid, unresolved, or region-scoped.</param>
/// <param name="RegionCode">The explicit ISO region when supplied and accepted.</param>
/// <param name="SearchKey">An exact region-scoped key, or <see langword="null"/> when unresolved.</param>
/// <param name="E164">Always <see langword="null"/> until a maintained parser validates E.164.</param>
public readonly record struct NormalizedSearchPhone(
    int ProfileVersion,
    PhoneSearchNormalizationStatus Status,
    string? RegionCode,
    string? SearchKey,
    string? E164
)
{
    /// <summary>Creates the fail-closed result for unsupported or unbounded phone input.</summary>
    public static NormalizedSearchPhone Invalid =>
        new(
            ContactSearchNormalizer.CurrentPhoneProfileVersion,
            PhoneSearchNormalizationStatus.Invalid,
            null,
            null,
            null
        );
}
