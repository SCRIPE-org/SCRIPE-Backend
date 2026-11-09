using System.Globalization;
using System.Text.RegularExpressions;
using CustomFields.Domain.Enums;

namespace CustomFields.Application.ValueTypes;

/// <summary>
/// National ID and numeric/length range validation presets for <see cref="ValidatorPresets"/>.
/// </summary>
public static partial class ValidatorPresets
{
    /// <summary>
    /// Egyptian National ID (14 digits) structure:
    /// - Digit 1: Century marker (2 for 1900-1999, 3 for 2000-2099)
    /// - Digits 2-7: Date of birth (YYMMDD)
    /// - Digits 8-9: Governorate code
    /// - Digits 10-13: Serial number
    /// - Digit 14: Check digit
    /// Validates structure and birth date validity without an unconfirmed proprietary checksum algorithm.
    /// </summary>
    public static readonly Regex EgyptianNationalIdPattern = new(
        @"^[23]\d{2}(0[1-9]|1[0-2])(0[1-9]|[12]\d|3[01])\d{7}$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture,
        MatchTimeout
    );

    /// <summary>Egyptian National ID maximum character length ceiling (14 digits).</summary>
    public const int EgyptianNationalIdMaxLength = 14;

    /// <summary>
    /// Saudi National ID / Iqama resident ID number: exactly 10 digits starting with 1 (citizens) or 2 (residents).
    /// </summary>
    public static readonly Regex SaudiNationalIdPattern = new(
        @"^[12]\d{9}$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture,
        MatchTimeout
    );

    /// <summary>Saudi National ID / Iqama fixed length ceiling (10 digits).</summary>
    public const int SaudiNationalIdMaxLength = 10;

    /// <summary>
    /// Validates the Saudi National ID / Iqama check digit using the standard Luhn algorithm.
    /// </summary>
    /// <param name="id">The 10-digit Saudi ID or Iqama number.</param>
    /// <returns>True if the checksum is valid; otherwise false.</returns>
    public static bool IsValidSaudiNationalIdChecksum(string id)
    {
        var sum = 0;
        for (var i = 0; i < id.Length; i++)
        {
            var digit = id[i] - '0';
            if (i % 2 == 0)
            {
                digit *= 2;
                if (digit > 9)
                {
                    digit -= 9;
                }
            }

            sum += digit;
        }

        return sum % 10 == 0;
    }

    /// <summary>
    /// UAE Emirates ID: 784-YYYY-XXXXXXX-C (15 digits total, optionally formatted with hyphens).
    /// </summary>
    public static readonly Regex EmiratiNationalIdPattern = new(
        @"^784-?\d{4}-?\d{7}-?\d$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture,
        MatchTimeout
    );

    /// <summary>Emirati National ID maximum character length ceiling (18 characters including hyphens).</summary>
    public const int EmiratiNationalIdMaxLength = 18;

    /// <summary>
    /// Number styles used for numeric range bound and value parsing.
    /// Excludes thousands separators to prevent ambiguity with comma-separated range parameters.
    /// </summary>
    private const NumberStyles NumericRangeStyles =
        NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint;

    /// <summary>
    /// Parses a NumericRange parameter of the format "{min},{max}", where either side may be empty for open bounds.
    /// </summary>
    /// <param name="param">The comma-separated range parameter string.</param>
    /// <param name="min">The parsed minimum decimal bound, or null if open-ended.</param>
    /// <param name="max">The parsed maximum decimal bound, or null if open-ended.</param>
    /// <returns>True if the parameter is a valid range specification; otherwise false.</returns>
    public static bool TryParseNumericRange(string? param, out decimal? min, out decimal? max)
    {
        min = null;
        max = null;

        var parts = (param ?? string.Empty).Split(',');
        if (parts.Length != 2)
        {
            return false;
        }

        if (
            !TryParseOptionalDecimal(parts[0], out min)
            || !TryParseOptionalDecimal(parts[1], out max)
        )
        {
            min = null;
            max = null;
            return false;
        }

        if (min is not null && max is not null && min > max)
        {
            min = null;
            max = null;
            return false;
        }

        return true;
    }

    /// <summary>
    /// Parses an optional decimal component from a range bound string.
    /// </summary>
    /// <param name="part">The string part to parse.</param>
    /// <param name="value">The parsed decimal, or null if the part was empty.</param>
    /// <returns>True if parsing succeeded or the part was empty; otherwise false.</returns>
    private static bool TryParseOptionalDecimal(string part, out decimal? value)
    {
        var trimmed = part.Trim();
        if (trimmed.Length == 0)
        {
            value = null;
            return true;
        }

        if (
            decimal.TryParse(
                trimmed,
                NumericRangeStyles,
                CultureInfo.InvariantCulture,
                out var parsed
            )
        )
        {
            value = parsed;
            return true;
        }

        value = null;
        return false;
    }

    /// <summary>
    /// Parses a submitted value string against the restrictive numeric range number styles.
    /// </summary>
    /// <param name="text">The text value to parse.</param>
    /// <param name="value">The parsed numeric decimal value.</param>
    /// <returns>True if the text is a valid numeric value; otherwise false.</returns>
    public static bool TryParseNumericRangeValue(string text, out decimal value) =>
        decimal.TryParse(text, NumericRangeStyles, CultureInfo.InvariantCulture, out value);

    /// <summary>
    /// Parses a LengthRange parameter of the format "{min},{max}" into non-negative character count bounds.
    /// </summary>
    /// <param name="param">The comma-separated length range parameter string.</param>
    /// <param name="min">The parsed minimum length bound, or null if open-ended.</param>
    /// <param name="max">The parsed maximum length bound, or null if open-ended.</param>
    /// <returns>True if the parameter is a valid length range specification; otherwise false.</returns>
    public static bool TryParseLengthRange(string? param, out int? min, out int? max)
    {
        min = null;
        max = null;

        var parts = (param ?? string.Empty).Split(',');
        if (parts.Length != 2)
        {
            return false;
        }

        if (
            !TryParseOptionalNonNegativeInt(parts[0], out min)
            || !TryParseOptionalNonNegativeInt(parts[1], out max)
        )
        {
            min = null;
            max = null;
            return false;
        }

        if (min is not null && max is not null && min > max)
        {
            min = null;
            max = null;
            return false;
        }

        return true;
    }

    /// <summary>
    /// Parses an optional non-negative integer from a length range bound string.
    /// </summary>
    /// <param name="part">The string part to parse.</param>
    /// <param name="value">The parsed integer, or null if the part was empty.</param>
    /// <returns>True if parsing succeeded with a non-negative value or the part was empty; otherwise false.</returns>
    private static bool TryParseOptionalNonNegativeInt(string part, out int? value)
    {
        var trimmed = part.Trim();
        if (trimmed.Length == 0)
        {
            value = null;
            return true;
        }

        if (
            int.TryParse(
                trimmed,
                NumberStyles.Integer,
                CultureInfo.InvariantCulture,
                out var parsed
            )
            && parsed >= 0
        )
        {
            value = parsed;
            return true;
        }

        value = null;
        return false;
    }
}
