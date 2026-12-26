using System.Text.RegularExpressions;

namespace Core.Domain.Utilities;

/// <summary>
/// Shared validator and normalizer for Egypt-first and international E.164 phone numbers,
/// as well as official Egyptian 14-digit National ID rules.
/// </summary>
public static partial class EgyptPhoneAndNationalIdValidator
{
    private static readonly HashSet<string> ValidEgyptianGovernorateCodes = new(
        StringComparer.Ordinal
    )
    {
        "01",
        "02",
        "03",
        "04",
        "11",
        "12",
        "13",
        "14",
        "15",
        "16",
        "17",
        "18",
        "19",
        "21",
        "22",
        "23",
        "24",
        "25",
        "26",
        "27",
        "28",
        "29",
        "31",
        "32",
        "33",
        "34",
        "35",
        "88",
    };

    private static readonly Regex AllowedPhoneCharsRegex = AllowedPhoneCharsCompiled();
    private static readonly Regex FourteenDigitsRegex = FourteenDigitsCompiled();

    [GeneratedRegex(@"^(\+|00)?[0-9\s\-().]+$", RegexOptions.CultureInvariant)]
    private static partial Regex AllowedPhoneCharsCompiled();

    [GeneratedRegex(@"^\d{14}$", RegexOptions.CultureInvariant)]
    private static partial Regex FourteenDigitsCompiled();

    /// <summary>
    /// Validates and consistently normalizes an optional phone number (Egypt default country,
    /// international E.164 support). Null or empty returns <c>null</c> without error;
    /// whitespace-only or malformed inputs return <c>IsValid = false</c>.
    /// </summary>
    public static (
        bool IsValid,
        string? Normalized,
        string? ErrorMessage
    ) ValidateAndNormalizePhone(string? rawPhone, bool allowEgyptianLandline = true)
    {
        if (rawPhone is null || rawPhone.Length == 0)
        {
            return (true, null, null);
        }

        var trimmed = rawPhone.Trim();
        if (trimmed.Length == 0)
        {
            return (false, null, "Phone number cannot be empty or whitespace.");
        }

        if (trimmed.Length > 50 || !AllowedPhoneCharsRegex.IsMatch(trimmed))
        {
            return (
                false,
                null,
                "Invalid phone number format. Only digits and phone formatting characters are allowed."
            );
        }

        // Strip formatting characters while keeping optional leading '+'
        var hasPlus = trimmed.StartsWith('+');
        var rawBody = hasPlus ? trimmed[1..] : trimmed;
        if (rawBody.Contains('+'))
        {
            return (false, null, "Invalid phone number format.");
        }

        Span<char> buffer = stackalloc char[rawBody.Length];
        var len = 0;
        foreach (var ch in rawBody)
        {
            if (char.IsAsciiDigit(ch))
            {
                buffer[len++] = ch;
            }
        }

        var digits = new string(buffer[..len]);
        if (digits.Length == 0)
        {
            return (false, null, "Invalid phone number format.");
        }

        // Convert 00-prefixed international form to E.164 '+' form
        if (!hasPlus && digits.StartsWith("00", StringComparison.Ordinal))
        {
            digits = digits[2..];
            hasPlus = true;
        }

        if (hasPlus)
        {
            if (digits.Length < 7 || digits.Length > 15 || digits[0] == '0')
            {
                return (
                    false,
                    null,
                    "Invalid international phone number. Must contain 7 to 15 digits with country calling code."
                );
            }

            // Egypt country calling code (+20)
            if (digits.StartsWith("20", StringComparison.Ordinal))
            {
                var rest = digits[2..];
                return ValidateEgyptSubscriberDigits(rest, allowEgyptianLandline);
            }

            // Other international country codes: E.164 digits validated above
            return (true, "+" + digits, null);
        }

        // Without '+': allow compact 20... form only when matching valid Egypt length (11 or 12 digits total)
        if (digits.StartsWith("20", StringComparison.Ordinal) && digits.Length is 11 or 12)
        {
            var rest = digits[2..];
            return ValidateEgyptSubscriberDigits(rest, allowEgyptianLandline);
        }

        // Default country is Egypt: national numbers must begin with '0'
        if (!digits.StartsWith('0'))
        {
            return (
                false,
                null,
                "Invalid Egyptian phone number. Enter 11 digits starting with 010, 011, 012, or 015, or include a '+' country code."
            );
        }

        return ValidateEgyptNationalDigits(digits, allowEgyptianLandline);
    }

    private static (
        bool IsValid,
        string? Normalized,
        string? ErrorMessage
    ) ValidateEgyptSubscriberDigits(string restAfter20, bool allowEgyptianLandline)
    {
        if (string.IsNullOrEmpty(restAfter20))
        {
            return (false, null, "Invalid Egyptian phone number after +20.");
        }

        // Reject double trunk zeros such as +2000...
        if (restAfter20.StartsWith("00", StringComparison.Ordinal))
        {
            return (false, null, "Invalid Egyptian phone number format.");
        }

        var national = restAfter20[0] == '0' ? restAfter20 : "0" + restAfter20;
        return ValidateEgyptNationalDigits(national, allowEgyptianLandline);
    }

    private static (
        bool IsValid,
        string? Normalized,
        string? ErrorMessage
    ) ValidateEgyptNationalDigits(string nationalDigits, bool allowEgyptianLandline)
    {
        if (nationalDigits.StartsWith("01", StringComparison.Ordinal))
        {
            if (nationalDigits.Length != 11)
            {
                return (
                    false,
                    null,
                    "Egyptian mobile numbers must be exactly 11 digits starting with 010, 011, 012, or 015."
                );
            }

            var thirdDigit = nationalDigits[2];
            if (thirdDigit is not ('0' or '1' or '2' or '5'))
            {
                return (
                    false,
                    null,
                    "Invalid Egyptian mobile prefix. Valid mobile prefixes are 010, 011, 012, and 015."
                );
            }

            return (true, "+20" + nationalDigits[1..], null);
        }

        if (!allowEgyptianLandline)
        {
            return (
                false,
                null,
                "Egyptian mobile numbers must be exactly 11 digits starting with 010, 011, 012, or 015."
            );
        }

        // Egyptian landlines: 02 (10 digits), 03 (9 digits), or regional area codes 04x/05x/06x/08x/09x (9-10 digits)
        if (nationalDigits.Length is >= 9 and <= 10 && nationalDigits[1] is >= '2' and <= '9')
        {
            return (true, "+20" + nationalDigits[1..], null);
        }

        return (false, null, "Invalid Egyptian phone number format.");
    }

    public static bool IsValidPhone(string? phone, bool allowEgyptianLandline = true) =>
        ValidateAndNormalizePhone(phone, allowEgyptianLandline).IsValid;

    public static string? NormalizePhoneOrTrim(string? phone)
    {
        if (string.IsNullOrWhiteSpace(phone))
        {
            return null;
        }

        var res = ValidateAndNormalizePhone(phone);
        return res.IsValid && res.Normalized != null ? res.Normalized : phone.Trim();
    }

    /// <summary>
    /// Returns deduplicated candidate representations (canonical E.164 plus legacy Egyptian
    /// local/international variants when applicable) for SQL-translatable duplicate detection.
    /// </summary>
    public static IReadOnlyList<string> GetEquivalentPhoneCandidates(string? rawPhone)
    {
        if (string.IsNullOrWhiteSpace(rawPhone))
        {
            return Array.Empty<string>();
        }

        var trimmed = rawPhone.Trim();
        var candidates = new HashSet<string>(StringComparer.Ordinal) { trimmed };
        var result = ValidateAndNormalizePhone(trimmed);
        if (result.IsValid && !string.IsNullOrEmpty(result.Normalized))
        {
            candidates.Add(result.Normalized);
            if (
                result.Normalized.StartsWith("+20", StringComparison.Ordinal)
                && result.Normalized.Length > 3
            )
            {
                var subscriber = result.Normalized[3..]; // e.g. 1112345678
                candidates.Add("0" + subscriber);        // 01112345678
                candidates.Add("0020" + subscriber);     // 00201112345678
                candidates.Add("+200" + subscriber);     // +2001112345678
                candidates.Add("20" + subscriber);       // 201112345678
            }
        }

        return candidates.ToArray();
    }

    public static bool IsEgyptianNationality(string? nationality)
    {
        if (string.IsNullOrWhiteSpace(nationality))
        {
            return true; // Egypt is the default rule when nationality is unspecified or Egyptian
        }

        var normalized = nationality.Trim();
        return normalized.Equals("Egypt", StringComparison.OrdinalIgnoreCase)
            || normalized.Equals("Egyptian", StringComparison.OrdinalIgnoreCase)
            || normalized.Equals("EG", StringComparison.OrdinalIgnoreCase)
            || normalized.Equals("EGY", StringComparison.OrdinalIgnoreCase)
            || normalized.Equals("مصر", StringComparison.Ordinal)
            || normalized.Equals("مصري", StringComparison.Ordinal)
            || normalized.Equals("مصرية", StringComparison.Ordinal);
    }

    /// <summary>
    /// Validates Egyptian 14-digit National ID: 14 digits, century digit (2 or 3),
    /// valid calendar date of birth not in the future, and approved governorate code.
    /// Does not apply an undocumented checksum algorithm.
    /// </summary>
    public static (bool IsValid, string? ErrorMessage) ValidateEgyptianNationalId(
        string? rawNationalId,
        DateTime? referenceUtcNow = null
    )
    {
        if (rawNationalId is null || rawNationalId.Length == 0)
        {
            return (true, null);
        }

        var trimmed = rawNationalId.Trim();
        if (trimmed.Length == 0)
        {
            return (false, "National ID cannot be whitespace.");
        }

        if (!FourteenDigitsRegex.IsMatch(trimmed))
        {
            return (false, "Egyptian National ID must be exactly 14 digits.");
        }

        var century = trimmed[0];
        if (century is not ('2' or '3'))
        {
            return (false, "Egyptian National ID century digit must be 2 (1900s) or 3 (2000s).");
        }

        var yy = int.Parse(trimmed.AsSpan(1, 2));
        var mm = int.Parse(trimmed.AsSpan(3, 2));
        var dd = int.Parse(trimmed.AsSpan(5, 2));

        var year = (century == '2' ? 1900 : 2000) + yy;
        if (mm is < 1 or > 12 || dd < 1 || dd > DateTime.DaysInMonth(year, mm))
        {
            return (false, "Egyptian National ID contains an invalid date of birth.");
        }

        var dob = new DateTime(year, mm, dd, 0, 0, 0, DateTimeKind.Utc);
        var today = (referenceUtcNow ?? DateTime.UtcNow).Date;
        if (dob > today)
        {
            return (false, "Egyptian National ID date of birth cannot be in the future.");
        }

        var governorateCode = trimmed.Substring(7, 2);
        if (!ValidEgyptianGovernorateCodes.Contains(governorateCode))
        {
            return (false, "Egyptian National ID contains an unrecognized governorate code.");
        }

        return (true, null);
    }

    public static bool IsValidEgyptianNationalId(string? rawNationalId) =>
        ValidateEgyptianNationalId(rawNationalId).IsValid;
}
