using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.RegularExpressions;
using CustomFields.Domain.Enums;

namespace CustomFields.Application.ValueTypes;

/// <summary>
/// The pattern and rule validation table backing custom field value validation.
/// Every pattern is compiled with a bounded execution timeout to guarantee predictable execution time.
/// </summary>
public static partial class ValidatorPresets
{
    /// <summary>
    /// Per-call regex match timeout wired into regex constructors to prevent catastrophic backtracking.
    /// Input length caps are applied prior to regex evaluation, ensuring microsecond execution.
    /// </summary>
    public static readonly TimeSpan MatchTimeout = TimeSpan.FromMilliseconds(100);

    /// <summary>
    /// ISO 9362 SWIFT/BIC: 4-letter institution code + 2-letter ISO 3166-1 country code +
    /// 2-character location code, optionally followed by a 3-character branch code.
    /// Exactly 8 or 11 characters, uppercase alphanumeric only.
    /// </summary>
    public static readonly Regex SwiftBicPattern = new(
        @"^[A-Z]{6}[A-Z0-9]{2}([A-Z0-9]{3})?$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture,
        MatchTimeout
    );

    /// <summary>ISO 9362 SWIFT/BIC maximum character length ceiling (11 characters).</summary>
    public const int SwiftBicMaxLength = 11;

    /// <summary>
    /// ISO 13616 IBAN format shape: 2-letter ISO 3166-1 country code, 2 decimal check digits,
    /// followed by 11 to 30 alphanumeric BBAN characters (total 15-34 characters).
    /// </summary>
    public static readonly Regex IbanPattern = new(
        @"^[A-Z]{2}[0-9]{2}[A-Z0-9]{11,30}$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture,
        MatchTimeout
    );

    /// <summary>ISO 13616 IBAN maximum character length ceiling (34 characters).</summary>
    public const int IbanMaxLength = 34;

    /// <summary>
    /// Validates the ISO 13616 IBAN checksum using the standard ISO 7064 MOD97-10 algorithm.
    /// Rearranges the first 4 characters to the tail, expands letters to two-digit numbers,
    /// and verifies that the resulting integer modulo 97 equals 1.
    /// </summary>
    /// <param name="iban">The IBAN string matching the IBAN structural pattern.</param>
    /// <returns>True if the checksum is valid; otherwise false.</returns>
    public static bool IsValidIbanChecksum(string iban)
    {
        var rearranged = iban[4..] + iban[..4];
        var numeric = new StringBuilder(rearranged.Length * 2);
        foreach (var c in rearranged)
        {
            if (c is >= '0' and <= '9')
            {
                numeric.Append(c);
            }
            else
            {
                numeric.Append((c - 'A' + 10).ToString(CultureInfo.InvariantCulture));
            }
        }

        return BigInteger.Parse(numeric.ToString(), CultureInfo.InvariantCulture) % 97 == 1;
    }

    /// <summary>
    /// IMEI (International Mobile Equipment Identity, 3GPP TS 23.003): exactly 15 decimal digits.
    /// </summary>
    public static readonly Regex ImeiPattern = new(
        @"^[0-9]{15}$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture,
        MatchTimeout
    );

    /// <summary>3GPP TS 23.003 IMEI fixed character length ceiling (15 digits).</summary>
    public const int ImeiMaxLength = 15;

    /// <summary>
    /// Validates the Luhn checksum (ISO/IEC 7812-1) for a 15-digit IMEI number.
    /// </summary>
    /// <param name="imei">The 15-digit IMEI string.</param>
    /// <returns>True if the Luhn checksum is valid; otherwise false.</returns>
    public static bool IsValidImeiChecksum(string imei)
    {
        var sum = 0;
        for (var i = 0; i < imei.Length; i++)
        {
            var digit = imei[imei.Length - 1 - i] - '0';
            if (i % 2 == 1)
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
    /// Vehicle license plate format: alphanumeric characters, spaces, and hyphens (length 2-15).
    /// Kept deliberately flexible to accommodate international multi-jurisdiction plate formats without blocking valid input.
    /// </summary>
    public static readonly Regex VehiclePlatePattern = new(
        @"^[A-Za-z0-9 \-]{2,15}$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture,
        MatchTimeout
    );

    /// <summary>Vehicle license plate maximum character length ceiling (15 characters).</summary>
    public const int VehiclePlateMaxLength = 15;
}
