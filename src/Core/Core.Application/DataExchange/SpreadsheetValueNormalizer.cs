using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Core.Application.DataExchange;

/// <summary>
/// Normalizes and strictly validates spreadsheet cell values across Arabic/English MENA and enterprise formats
/// in deterministic linear time O(n) without silent ASCII coercion or ReDoS-prone regexes.
/// </summary>
public static partial class SpreadsheetValueNormalizer
{
    private static readonly string[] OffsetAwareDateFormats =
    [
        "yyyy-MM-ddTHH:mm:ssZ",
        "yyyy-MM-ddTHH:mm:ss.fffZ",
        "yyyy-MM-ddTHH:mm:ss.fffffffZ",
        "yyyy-MM-ddTHH:mm:ssK",
        "yyyy-MM-ddTHH:mm:ss.fffK",
        "yyyy-MM-ddTHH:mm:sszzz",
        "yyyy-MM-ddTHH:mm:ss.fffzzz",
        "yyyy-MM-dd HH:mm:ssK",
        "yyyy-MM-dd HH:mm:sszzz",
        "O",
    ];

    private static readonly string[] WallClockDateFormats =
    [
        "yyyy-MM-dd",
        "yyyy/MM/dd",
        "yyyy-MM-dd HH:mm:ss",
        "yyyy-MM-dd HH:mm",
        "yyyy/MM/dd HH:mm:ss",
        "yyyy/MM/dd HH:mm",
        "yyyy-MM-ddTHH:mm:ss",
        "yyyy-MM-ddTHH:mm:ss.fff",
        "dd/MM/yyyy",
        "d/M/yyyy",
        "dd-MM-yyyy",
        "d-M-yyyy",
        "dd/MM/yyyy HH:mm:ss",
        "dd/MM/yyyy HH:mm",
        "d/M/yyyy HH:mm:ss",
        "d/M/yyyy HH:mm",
        "dd-MM-yyyy HH:mm:ss",
        "dd-MM-yyyy HH:mm",
        "MM/dd/yyyy",
        "M/d/yyyy",
        "MM/dd/yyyy HH:mm:ss",
        "MM/dd/yyyy HH:mm",
        "dd MMM yyyy",
        "d MMM yyyy",
        "dd-MMM-yyyy",
        "d-MMM-yyyy",
        "dd MMM yyyy HH:mm:ss",
        "dd MMM yyyy HH:mm",
        "d MMM yyyy HH:mm:ss",
        "d MMM yyyy HH:mm",
        "dd-MMM-yyyy HH:mm:ss",
        "dd-MMM-yyyy HH:mm",
        "d-MMM-yyyy HH:mm:ss",
        "d-MMM-yyyy HH:mm",
        "dd MMMM yyyy",
        "d MMMM yyyy",
        "dd-MMMM-yyyy",
        "d-MMMM-yyyy",
        "MMM dd, yyyy",
        "MMM d, yyyy",
        "MMMM dd, yyyy",
        "MMMM d, yyyy",
        "yyyy MMM dd",
        "yyyy-MMM-dd",
        "dd/MM/yyyy hh:mm tt",
        "MM/dd/yyyy hh:mm tt",
        "yyyy-MM-dd hh:mm tt",
        "dd MMM yyyy hh:mm tt",
        "dd-MMM-yyyy hh:mm tt",
        "MMM dd, yyyy hh:mm tt",
    ];

    private static readonly string[] PrefixAndSuffixCurrencyTokens =
    [
        "SAR",
        "EGP",
        "AED",
        "USD",
        "EUR",
        "GBP",
        "ر.س.",
        "ر.س",
        "ج.م.",
        "ج.م",
        "د.إ.",
        "د.إ",
        "$",
        "€",
        "£",
        "﷼",
    ];

    /// <summary>
    /// Converts Eastern Arabic-Indic (٠-٩) and Extended Arabic-Indic (۰-۹) digits to Western ASCII digits (0-9)
    /// and replaces Arabic decimal/thousands separators where unambiguous.
    /// </summary>
    public static string NormalizeDigits(string? input)
    {
        if (string.IsNullOrEmpty(input))
            return string.Empty;

        StringBuilder? sb = null;
        for (var i = 0; i < input.Length; i++)
        {
            var ch = input[i];
            char? mapped = ch switch
            {
                >= '\u0660' and <= '\u0669' => (char)('0' + (ch - '\u0660')),
                >= '\u06F0' and <= '\u06F9' => (char)('0' + (ch - '\u06F0')),
                '\u066B' => '.', // Arabic decimal separator
                '\u066C' => ',', // Arabic thousands separator
                _ => null,
            };

            if (mapped.HasValue)
            {
                sb ??= new StringBuilder(input, 0, i, input.Length);
                sb.Append(mapped.Value);
            }
            else if (sb is not null)
            {
                sb.Append(ch);
            }
        }

        return sb?.ToString() ?? input;
    }

    /// <summary>
    /// Detects spreadsheet null-sentinel placeholder strings (EN/AR/symbol) after cleaning invisible controls,
    /// Arabic diacritics, and internal whitespace. Empty/whitespace strings return false.
    /// </summary>
    public static bool IsNullPlaceholder(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return false;

        var clean = SanitizeInvisibleAndCompatibility(raw, normalizeCompatibility: true);
        clean = NormalizeArabicText(clean, stripDiacritics: true, normalizeLetters: false);
        clean = CollapseWhitespaceInternal(clean, trimEnds: true);

        return clean.ToLowerInvariant() switch
        {
            "n/a"
            or "#n/a"
            or "na"
            or "null"
            or "nil"
            or "none"
            or "-"
            or "—"
            or "–"
            or "--"
            or "غير متاح"
            or "لا يوجد" => true,
            _ => false,
        };
    }

    /// <summary>
    /// Strips Arabic Tashkeel diacritics (\u064B-\u065F, \u0670) and Tatweel (\u0640),
    /// and optionally folds Alef/Alef-Maksura/Persian letter variants cleanly in O(n).
    /// </summary>
    public static string NormalizeArabicText(
        string value,
        bool stripDiacritics = true,
        bool normalizeLetters = false
    )
    {
        if (string.IsNullOrEmpty(value))
            return string.Empty;

        StringBuilder? sb = null;
        for (var i = 0; i < value.Length; i++)
        {
            var ch = value[i];
            if (stripDiacritics && IsArabicDiacriticOrTatweel(ch))
            {
                sb ??= new StringBuilder(value, 0, i, value.Length);
                continue;
            }

            char? mapped = normalizeLetters
                ? ch switch
                {
                    '\u0623' or '\u0625' or '\u0622' or '\u0671' => '\u0627', // أ إ آ ٱ -> ا
                    '\u0649' or '\u06CC' => '\u064A', // ى ی -> ي
                    '\u06A9' => '\u0643', // ک -> ك
                    _ => null,
                }
                : null;

            if (mapped.HasValue)
            {
                sb ??= new StringBuilder(value, 0, i, value.Length);
                sb.Append(mapped.Value);
            }
            else if (sb is not null)
            {
                sb.Append(ch);
            }
        }

        return sb?.ToString() ?? value;
    }

    /// <summary>
    /// Normalizes MENA and international phone strings in O(n): converts Arabic-Indic digits first,
    /// strips formatting punctuation, converts leading 00 to +, preserves existing +, and optionally
    /// prepends a default country dial code for local trunk 0... or missing-+ numbers.
    /// </summary>
    public static string NormalizePhoneNumber(string raw, string? defaultDialCode = null)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return string.Empty;

        var cleaned = SanitizeInvisibleAndCompatibility(raw, normalizeCompatibility: true).Trim();
        if (UnescapeSignedNumericApostrophe(cleaned) is { } unescaped)
            cleaned = unescaped;

        if (cleaned.StartsWith("tel:", StringComparison.OrdinalIgnoreCase))
            cleaned = cleaned[4..].Trim();

        cleaned = NormalizeDigits(cleaned);
        if (LooksLikeScientificNotation(cleaned))
            return cleaned;

        var sb = new StringBuilder(cleaned.Length + 4);
        var seenDigit = false;
        var hasLeadingPlus = false;

        foreach (var ch in cleaned)
        {
            if (ch == '+' && !seenDigit && !hasLeadingPlus)
            {
                hasLeadingPlus = true;
                sb.Append('+');
            }
            else if (ch is >= '0' and <= '9')
            {
                seenDigit = true;
                sb.Append(ch);
            }
        }

        if (!seenDigit)
            return cleaned;

        var extracted = sb.ToString();
        if (extracted.StartsWith("00", StringComparison.Ordinal) && extracted.Length > 2)
            extracted = "+" + extracted[2..];

        if (extracted.StartsWith('+'))
            return extracted;

        var normalizedDial = NormalizeDialCodePrefix(defaultDialCode);
        if (string.IsNullOrEmpty(normalizedDial))
            return extracted;

        var dialDigits = normalizedDial.AsSpan(1);
        if (extracted.StartsWith('0'))
            return normalizedDial + extracted[1..];

        if (
            extracted.AsSpan().StartsWith(dialDigits, StringComparison.Ordinal)
            && extracted.Length >= dialDigits.Length + 8
        )
        {
            return "+" + extracted;
        }

        return normalizedDial + extracted;
    }

    /// <summary>
    /// Normalizes email strings in O(n): strips mailto: links (and query suffix), extracts
    /// "Display Name &lt;addr@domain&gt;" addresses, trims surrounding brackets, and lowercases the domain part.
    /// </summary>
    public static string NormalizeEmailAddress(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return string.Empty;

        var cleaned = SanitizeInvisibleAndCompatibility(raw, normalizeCompatibility: true).Trim();
        if (cleaned.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase))
        {
            cleaned = cleaned[7..].Trim();
            var queryIdx = cleaned.IndexOf('?');
            if (queryIdx >= 0)
                cleaned = cleaned[..queryIdx].Trim();
        }

        var ltIdx = cleaned.LastIndexOf('<');
        var gtIdx = cleaned.LastIndexOf('>');
        if (ltIdx >= 0 && gtIdx > ltIdx)
        {
            var inside = cleaned.Substring(ltIdx + 1, gtIdx - ltIdx - 1).Trim();
            if (!string.IsNullOrEmpty(inside))
                cleaned = inside;
        }

        var firstAt = cleaned.IndexOf('@');
        var lastAt = cleaned.LastIndexOf('@');
        if (firstAt > 0 && firstAt == lastAt && lastAt < cleaned.Length - 1)
        {
            var localPart = cleaned[..lastAt];
            var domainPart = cleaned[(lastAt + 1)..].ToLowerInvariant();
            return string.Concat(localPart, "@", domainPart);
        }

        return cleaned;
    }

    /// <summary>
    /// Splits delimited multi-value cells in O(n), trims/collapses whitespace, removes empty items,
    /// and deduplicates case-insensitively while preserving insertion order.
    /// </summary>
    public static IReadOnlyList<string> SplitAndDeduplicateMultiValues(string raw, string delimiter)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return [];

        var cleaned = SanitizeInvisibleAndCompatibility(raw, normalizeCompatibility: true);
        if (string.IsNullOrEmpty(delimiter))
        {
            var single = CollapseWhitespaceInternal(cleaned, trimEnds: true);
            return string.IsNullOrEmpty(single) ? [] : [single];
        }

        var parts = cleaned.Split(delimiter, StringSplitOptions.None);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var results = new List<string>(parts.Length);

        foreach (var part in parts)
        {
            var item = CollapseWhitespaceInternal(part, trimEnds: true);
            if (string.IsNullOrEmpty(item))
                continue;

            if (seen.Add(item))
                results.Add(item);
        }

        return results;
    }

    /// <summary>
    /// Produces a separator-insensitive, diacritic-free, invariant-lowercase token key retaining only letters and digits
    /// for resilient enum and header matching across English and Arabic inputs.
    /// </summary>
    public static string NormalizeTokenKey(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return string.Empty;

        var clean = SanitizeInvisibleAndCompatibility(value, normalizeCompatibility: true);
        clean = NormalizeDigits(clean);
        clean = NormalizeArabicText(clean, stripDiacritics: true, normalizeLetters: true);

        var sb = new StringBuilder(clean.Length);
        foreach (var ch in clean)
        {
            if (char.IsLetterOrDigit(ch))
                sb.Append(char.ToLowerInvariant(ch));
        }

        return sb.ToString();
    }

    /// <summary>
    /// Normalizes common Arabic orthographic variants for fuzzy lookup matching (alef, alef maksura, diacritics).
    /// </summary>
    public static string NormalizeForSearch(string? input)
    {
        if (string.IsNullOrWhiteSpace(input))
            return string.Empty;

        var clean = SanitizeInvisibleAndCompatibility(input, normalizeCompatibility: false);
        clean = NormalizeDigits(clean).Trim();
        clean = NormalizeArabicText(clean, stripDiacritics: true, normalizeLetters: true);
        return clean.ToLowerInvariant();
    }

    /// <summary>
    /// Applies enterprise O(n) transform rules cleanly before type parsing:
    /// NFKC + NBSP + zero-width/BiDi cleanup -> signed numeric unescape -> Arabic normalization ->
    /// null placeholder canonicalization -> whitespace collapse -> DefaultValue -> CaseMode.
    /// </summary>
    public static string? ApplyTransform(string? raw, DataExchangeTransformRule? transform)
    {
        if (raw is null)
        {
            var nullDefault = transform?.DefaultValue;
            if (string.IsNullOrEmpty(nullDefault))
                return null;
            return ApplyCasing(nullDefault, transform);
        }

        var trim = transform?.Trim ?? true;
        var normalizeCompatibility = transform?.NormalizeUnicodeCompatibility ?? true;
        var stripArabicDiacritics = transform?.StripArabicDiacritics ?? true;
        var normalizeArabicLetters = transform?.NormalizeArabicLetters ?? false;
        var canonicalizeNullTokens = transform?.CanonicalizeNullTokens ?? true;
        var collapseWhitespace = transform?.CollapseWhitespace ?? true;

        var clean = SanitizeInvisibleAndCompatibility(raw, normalizeCompatibility);

        if (trim)
            clean = clean.Trim();

        // Reverse spreadsheet-safe apostrophe prefix on purely signed numeric strings only.
        // Genuine formula strings ('=1+1) keep their apostrophe prefix for safety.
        if (UnescapeSignedNumericApostrophe(clean) is { } unescaped)
            clean = unescaped;

        if ((stripArabicDiacritics || normalizeArabicLetters) && !string.IsNullOrEmpty(clean))
            clean = NormalizeArabicText(clean, stripArabicDiacritics, normalizeArabicLetters);

        if (canonicalizeNullTokens && !string.IsNullOrEmpty(clean) && IsNullPlaceholder(clean))
            clean = null;

        if (collapseWhitespace && !string.IsNullOrEmpty(clean))
            clean = CollapseWhitespaceInternal(clean, trimEnds: trim);

        if (string.IsNullOrEmpty(clean) && !string.IsNullOrEmpty(transform?.DefaultValue))
            clean = transform.DefaultValue;

        if (string.IsNullOrEmpty(clean))
            return null;

        return ApplyCasing(clean, transform);
    }

    /// <summary>
    /// Detects redacted UI/export sentinel tokens that must never overwrite live values during Upsert/Update.
    /// </summary>
    public static bool LooksLikeMaskedSentinel(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return false;

        var trimmed = value.Trim();
        if (trimmed is "REDACTED" or "[REDACTED]" or "MASKED" or "[MASKED]")
            return true;

        var allDotsOrStars = true;
        foreach (var ch in trimmed)
        {
            if (ch is not ('•' or '*' or '●' or 'X'))
            {
                allDotsOrStars = false;
                break;
            }
        }

        return allDotsOrStars && trimmed.Length >= 3;
    }

    /// <summary>
    /// Returns true if a string matches standard UUID/GUID format so natural-key resolution can block raw GUID probing.
    /// </summary>
    public static bool LooksLikeRawGuid(string? value) =>
        !string.IsNullOrWhiteSpace(value) && Guid.TryParse(value.Trim(), out _);

    /// <summary>
    /// Returns true if an inbound header is a diagnostic metadata column added by Rejected Workbooks (prefixed with '_').
    /// </summary>
    public static bool IsDiagnosticHeader(string? header) =>
        !string.IsNullOrWhiteSpace(header) && header.TrimStart().StartsWith('_');

    /// <summary>
    /// Detects Excel scientific notation corruption (e.g. "1.23E+11" or "2.01E+12") for phone numbers/IDs.
    /// </summary>
    public static bool LooksLikeScientificNotation(string? value) =>
        !string.IsNullOrWhiteSpace(value) && ScientificNotationRegex().IsMatch(value.Trim());

    public static bool TryParseInt64Strict(string? raw, out long value) =>
        TryParseInt64Strict(raw, rule: null, out value);

    public static bool TryParseInt64Strict(
        string? raw,
        DataExchangeTransformRule? rule,
        out long value
    )
    {
        value = 0;
        if (string.IsNullOrWhiteSpace(raw))
            return false;

        var cleanedDigits = NormalizeDigits(
            SanitizeInvisibleAndCompatibility(raw, rule?.NormalizeUnicodeCompatibility ?? true)
        );
        if (cleanedDigits.Contains('.'))
            return false;

        if (!TryPrepareNumericString(raw, rule, out var canonical) || canonical.Contains('.'))
            return false;

        return long.TryParse(
            canonical,
            NumberStyles.AllowLeadingSign,
            CultureInfo.InvariantCulture,
            out value
        );
    }

    public static bool TryParseDecimalStrict(string? raw, out decimal value) =>
        TryParseDecimalStrict(raw, rule: null, out value);

    public static bool TryParseDecimalStrict(
        string? raw,
        DataExchangeTransformRule? rule,
        out decimal value
    )
    {
        value = 0m;
        if (!TryPrepareNumericString(raw, rule, out var canonical))
            return false;

        return decimal.TryParse(
            canonical,
            NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
            CultureInfo.InvariantCulture,
            out value
        );
    }

    public static bool TryParseBooleanStrict(string? raw, out bool value)
    {
        value = false;
        if (string.IsNullOrWhiteSpace(raw))
            return false;

        var cleaned = SanitizeInvisibleAndCompatibility(raw, normalizeCompatibility: true);
        cleaned = NormalizeDigits(cleaned);
        cleaned = NormalizeArabicText(cleaned, stripDiacritics: true, normalizeLetters: false);
        var normalized = CollapseWhitespaceInternal(cleaned, trimEnds: true).ToLowerInvariant();

        switch (normalized)
        {
            case "true":
            case "yes":
            case "y":
            case "1":
            case "on":
            case "active":
            case "enabled":
            case "نعم":
            case "صح":
            case "مفعل":
                value = true;
                return true;
            case "false":
            case "no":
            case "n":
            case "0":
            case "off":
            case "inactive":
            case "disabled":
            case "لا":
            case "خطأ":
            case "غير مفعل":
                value = false;
                return true;
            default:
                return false;
        }
    }

    public static bool TryParseDateTimeUtcStrict(
        string? raw,
        string? explicitFormat,
        string? sourceTimeZoneId,
        out DateTime utcValue
    )
    {
        utcValue = default;
        if (string.IsNullOrWhiteSpace(raw))
            return false;

        var cleaned = SanitizeInvisibleAndCompatibility(raw, normalizeCompatibility: true);
        cleaned = NormalizeDigits(cleaned);
        var normalized = CollapseWhitespaceInternal(cleaned, trimEnds: true);
        if (string.IsNullOrEmpty(normalized))
            return false;

        var tz = ResolveTimeZone(sourceTimeZoneId);

        if (!string.IsNullOrWhiteSpace(explicitFormat))
        {
            var trimmedFormat = explicitFormat.Trim();
            if (
                (trimmedFormat.Contains('K') || trimmedFormat.Contains('z') || trimmedFormat == "O")
                && HasExplicitTimeZoneDesignator(normalized)
                && DateTimeOffset.TryParseExact(
                    normalized,
                    trimmedFormat,
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.AllowWhiteSpaces,
                    out var exactDto
                )
            )
            {
                utcValue = exactDto.UtcDateTime;
                return true;
            }

            if (
                DateTime.TryParseExact(
                    normalized,
                    trimmedFormat,
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.AllowWhiteSpaces,
                    out var exactDt
                )
            )
            {
                utcValue = ConvertToUtc(exactDt, tz);
                return true;
            }
            return false;
        }

        // Check if Excel numeric OADate serial (strict range 1..2958465, rejecting scientific notation)
        if (
            !LooksLikeScientificNotation(normalized)
            && !normalized.Contains('-')
            && !normalized.Contains('/')
            && !normalized.Contains(':')
            && double.TryParse(
                normalized,
                NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
                CultureInfo.InvariantCulture,
                out var serial
            )
            && serial is >= 1 and <= 2958465
        )
        {
            var oaDt = DateTime.FromOADate(serial);
            utcValue = ConvertToUtc(oaDt, tz);
            return true;
        }

        // Parse strings carrying explicit timezone offsets/Z first while preserving their exact offset
        if (
            HasExplicitTimeZoneDesignator(normalized)
            && DateTimeOffset.TryParseExact(
                normalized,
                OffsetAwareDateFormats,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AllowWhiteSpaces,
                out var dtoExact
            )
        )
        {
            utcValue = dtoExact.UtcDateTime;
            return true;
        }

        // Parse wall-clock formats and convert to UTC using SourceTimeZoneId
        if (
            DateTime.TryParseExact(
                normalized,
                WallClockDateFormats,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AllowWhiteSpaces,
                out var parsedDt
            )
        )
        {
            utcValue = ConvertToUtc(parsedDt, tz);
            return true;
        }

        return false;
    }

    private static bool HasExplicitTimeZoneDesignator(ReadOnlySpan<char> value)
    {
        if (value.Length < 2)
            return false;

        // Trailing UTC designator: ...Z / ...z
        if (value[^1] is 'Z' or 'z' && (char.IsDigit(value[^2]) || value[^2] == ' '))
            return true;

        // Trailing explicit offset ±HH:mm (e.g. +03:00, -05:30)
        if (
            value.Length >= 7
            && value[^6] is '+' or '-'
            && char.IsDigit(value[^5])
            && char.IsDigit(value[^4])
            && value[^3] == ':'
            && char.IsDigit(value[^2])
            && char.IsDigit(value[^1])
        )
        {
            return true;
        }

        // Trailing compact offsets (±HHmm, ±HH, ±H) only after a time component (colon before sign)
        // so date strings like "10-05-2026" or "2026-05-10" are never misclassified as offsets.
        var lastColon = value.LastIndexOf(':');
        if (lastColon <= 0)
            return false;

        var tail = value[(lastColon + 1)..];
        var signIndex = tail.LastIndexOfAny('+', '-');
        if (signIndex < 0)
            return false;

        var offsetDigits = tail[(signIndex + 1)..];
        if (offsetDigits.Length is not (1 or 2 or 4))
            return false;

        foreach (var ch in offsetDigits)
        {
            if (!char.IsDigit(ch))
                return false;
        }

        return true;
    }

    private static DateTime ConvertToUtc(DateTime dt, TimeZoneInfo tz)
    {
        if (dt.Kind == DateTimeKind.Utc)
            return DateTime.SpecifyKind(dt, DateTimeKind.Utc);

        var unspecified = DateTime.SpecifyKind(dt, DateTimeKind.Unspecified);
        return DateTime.SpecifyKind(
            TimeZoneInfo.ConvertTimeToUtc(unspecified, tz),
            DateTimeKind.Utc
        );
    }

    private static TimeZoneInfo ResolveTimeZone(string? id)
    {
        if (string.IsNullOrWhiteSpace(id))
            return TimeZoneInfo.Utc;

        var trimmed = id.Trim();
        if (
            trimmed.Equals("UTC", StringComparison.OrdinalIgnoreCase)
            || trimmed.Equals("Z", StringComparison.OrdinalIgnoreCase)
            || trimmed.Equals("GMT", StringComparison.OrdinalIgnoreCase)
        )
        {
            return TimeZoneInfo.Utc;
        }

        if (TimeZoneInfo.TryFindSystemTimeZoneById(trimmed, out var direct))
            return direct;

        if (
            TimeZoneInfo.TryConvertIanaIdToWindowsId(trimmed, out var windowsId)
            && TimeZoneInfo.TryFindSystemTimeZoneById(windowsId, out var fromIana)
        )
        {
            return fromIana;
        }

        if (
            TimeZoneInfo.TryConvertWindowsIdToIanaId(trimmed, out var ianaId)
            && TimeZoneInfo.TryFindSystemTimeZoneById(ianaId, out var fromWindows)
        )
        {
            return fromWindows;
        }

        return TimeZoneInfo.Utc;
    }

    private static string SanitizeInvisibleAndCompatibility(
        string input,
        bool normalizeCompatibility
    )
    {
        var working = normalizeCompatibility ? input.Normalize(NormalizationForm.FormKC) : input;
        var bidiCleaned = CsvFormulaGuard.StripBidiControls(working);

        StringBuilder? sb = null;
        for (var i = 0; i < bidiCleaned.Length; i++)
        {
            var ch = bidiCleaned[i];
            if (IsZeroWidthControl(ch))
            {
                sb ??= new StringBuilder(bidiCleaned, 0, i, bidiCleaned.Length);
                continue;
            }

            if (ch == '\u00A0')
            {
                sb ??= new StringBuilder(bidiCleaned, 0, i, bidiCleaned.Length);
                sb.Append(' ');
                continue;
            }

            sb?.Append(ch);
        }

        return sb?.ToString() ?? bidiCleaned;
    }

    private static bool IsZeroWidthControl(char ch) =>
        ch is '\u200B' or '\u200C' or '\u200D' or '\uFEFF' or '\u2060';

    private static bool IsArabicDiacriticOrTatweel(char ch) =>
        ch is (>= '\u064B' and <= '\u065F') or '\u0670' or '\u0640';

    private static string? UnescapeSignedNumericApostrophe(string value)
    {
        if (
            value.Length >= 3
            && value[0] == '\''
            && (value[1] == '+' || value[1] == '-')
            && char.IsDigit(value[2])
        )
        {
            return value[1..];
        }

        return null;
    }

    private static string CollapseWhitespaceInternal(string value, bool trimEnds)
    {
        if (string.IsNullOrEmpty(value))
            return string.Empty;

        var firstNonWs = -1;
        var lastNonWs = -1;
        for (var i = 0; i < value.Length; i++)
        {
            if (!char.IsWhiteSpace(value[i]))
            {
                firstNonWs = i;
                break;
            }
        }

        if (firstNonWs < 0)
            return trimEnds ? string.Empty : value;

        for (var i = value.Length - 1; i >= firstNonWs; i--)
        {
            if (!char.IsWhiteSpace(value[i]))
            {
                lastNonWs = i;
                break;
            }
        }

        var sb = new StringBuilder(value.Length);
        if (!trimEnds && firstNonWs > 0)
            sb.Append(value, 0, firstNonWs);

        var inWs = false;
        for (var i = firstNonWs; i <= lastNonWs; i++)
        {
            var ch = value[i];
            if (char.IsWhiteSpace(ch))
            {
                if (!inWs)
                {
                    sb.Append(' ');
                    inWs = true;
                }
            }
            else
            {
                inWs = false;
                sb.Append(ch);
            }
        }

        if (!trimEnds && lastNonWs < value.Length - 1)
            sb.Append(value, lastNonWs + 1, value.Length - lastNonWs - 1);

        return sb.ToString();
    }

    private static string ApplyCasing(string value, DataExchangeTransformRule? rule)
    {
        if (!string.IsNullOrWhiteSpace(rule?.CaseMode))
        {
            return rule.CaseMode.Trim().ToLowerInvariant() switch
            {
                "lower" or "lowercase" => value.ToLowerInvariant(),
                "upper" or "uppercase" => value.ToUpperInvariant(),
                "title" or "titlecase" => CultureInfo.InvariantCulture.TextInfo.ToTitleCase(
                    value.ToLowerInvariant()
                ),
                "sentence" or "sentencecase" => ToSentenceCase(value),
                _ => value,
            };
        }

        if (rule?.Uppercase == true)
            return value.ToUpperInvariant();

        if (rule?.Lowercase == true)
            return value.ToLowerInvariant();

        return value;
    }

    private static string ToSentenceCase(string value)
    {
        var lower = value.ToLowerInvariant();
        var sb = new StringBuilder(lower.Length);
        var capitalizeNext = true;
        var sawSentencePunctuation = false;

        foreach (var ch in lower)
        {
            if (char.IsWhiteSpace(ch))
            {
                if (sawSentencePunctuation)
                {
                    capitalizeNext = true;
                    sawSentencePunctuation = false;
                }
                sb.Append(ch);
            }
            else if (ch is '.' or '!' or '?' or '؟')
            {
                sawSentencePunctuation = true;
                sb.Append(ch);
            }
            else if (char.IsLetter(ch))
            {
                sawSentencePunctuation = false;
                if (capitalizeNext)
                {
                    sb.Append(char.ToUpperInvariant(ch));
                    capitalizeNext = false;
                }
                else
                {
                    sb.Append(ch);
                }
            }
            else
            {
                sawSentencePunctuation = false;
                if (char.IsDigit(ch))
                    capitalizeNext = false;
                sb.Append(ch);
            }
        }

        return sb.ToString();
    }

    private static string NormalizeDialCodePrefix(string? dialCode)
    {
        if (string.IsNullOrWhiteSpace(dialCode))
            return string.Empty;

        var normalized = NormalizeDigits(dialCode.Trim());
        var sb = new StringBuilder(normalized.Length + 1);
        foreach (var ch in normalized)
        {
            if (ch is >= '0' and <= '9')
                sb.Append(ch);
        }

        if (sb.Length == 0)
            return string.Empty;

        var digits = sb.ToString();
        if (digits.StartsWith("00", StringComparison.Ordinal) && digits.Length > 2)
            digits = digits[2..];

        return "+" + digits;
    }

    private static bool TryPrepareNumericString(
        string? raw,
        DataExchangeTransformRule? rule,
        out string canonical
    )
    {
        canonical = string.Empty;
        if (string.IsNullOrWhiteSpace(raw))
            return false;

        var cleaned = SanitizeInvisibleAndCompatibility(
                raw,
                rule?.NormalizeUnicodeCompatibility ?? true
            )
            .Trim();

        if (cleaned.Length == 0 || cleaned[0] is '=' or '\'' or '@' or '\t' or '\r' or '\n')
        {
            return false;
        }

        cleaned = NormalizeDigits(cleaned);
        if (LooksLikeScientificNotation(cleaned))
            return false;

        var stripCurrencyAndGrouping = rule?.StripCurrencyAndGrouping ?? true;
        var convertAccountingNegatives = rule?.ConvertAccountingNegatives ?? true;

        var span = cleaned.AsSpan().Trim();
        var hasParens = false;
        var sign = '\0';
        var currencyStripped = false;
        var percentStripped = false;

        if (stripCurrencyAndGrouping && span.Length > 0 && span[^1] is '%' or '\u066A')
        {
            percentStripped = true;
            span = span[..^1].TrimEnd();
        }

        if (stripCurrencyAndGrouping)
            currencyStripped = TryPeelLeadingCurrency(ref span);

        if (span.Length >= 2 && span[0] == '(' && span[^1] == ')')
        {
            if (!convertAccountingNegatives)
                return false;

            hasParens = true;
            span = span[1..^1].Trim();
            if (!currencyStripped && stripCurrencyAndGrouping)
                currencyStripped = TryPeelLeadingCurrency(ref span);
        }

        if (span.Length > 0 && span[0] is '+' or '-')
        {
            if (hasParens)
                return false;

            sign = span[0];
            span = span[1..].Trim();
        }

        if (!currencyStripped && stripCurrencyAndGrouping)
            currencyStripped = TryPeelLeadingCurrency(ref span);

        if (!percentStripped && span.Length > 0 && span[^1] is '%' or '\u066A')
        {
            if (!stripCurrencyAndGrouping)
                return false;

            percentStripped = true;
            span = span[..^1].Trim();
        }

        if (!currencyStripped && stripCurrencyAndGrouping)
            _ = TryPeelTrailingCurrency(ref span);

        if (
            !percentStripped
            && !stripCurrencyAndGrouping
            && span.Length > 0
            && span[^1] is '%' or '\u066A'
        )
            return false;

        if (span.IsEmpty)
            return false;

        var normalizedBody = NormalizeNumericBody(span, stripCurrencyAndGrouping);
        if (normalizedBody is null)
            return false;

        canonical = (hasParens || sign == '-') ? "-" + normalizedBody : normalizedBody;
        return true;
    }

    private static bool TryPeelLeadingCurrency(ref ReadOnlySpan<char> span)
    {
        foreach (var token in PrefixAndSuffixCurrencyTokens)
        {
            if (!span.StartsWith(token, StringComparison.OrdinalIgnoreCase))
                continue;

            var rest = span[token.Length..];
            if (IsAsciiAlphaToken(token) && rest.Length > 0 && char.IsLetter(rest[0]))
                continue;

            span = rest.TrimStart();
            return true;
        }

        return false;
    }

    private static bool TryPeelTrailingCurrency(ref ReadOnlySpan<char> span)
    {
        foreach (var token in PrefixAndSuffixCurrencyTokens)
        {
            if (!span.EndsWith(token, StringComparison.OrdinalIgnoreCase))
                continue;

            var rest = span[..^token.Length];
            if (IsAsciiAlphaToken(token) && rest.Length > 0 && char.IsLetter(rest[^1]))
                continue;

            span = rest.TrimEnd();
            return true;
        }

        return false;
    }

    private static bool IsAsciiAlphaToken(string token) =>
        token.Length == 3 && token.All(char.IsAsciiLetter);

    private static string? NormalizeNumericBody(ReadOnlySpan<char> span, bool allowGrouping)
    {
        var withoutUnderscore = new StringBuilder(span.Length);
        var hasSpace = false;
        foreach (var ch in span)
        {
            if (ch == '_')
                continue;

            if (ch is (>= '0' and <= '9') or '.' or ',')
            {
                withoutUnderscore.Append(ch);
            }
            else if (ch == ' ')
            {
                if (!allowGrouping)
                    return null;
                hasSpace = true;
                withoutUnderscore.Append(ch);
            }
            else
            {
                return null;
            }
        }

        var rawBody = withoutUnderscore.ToString();
        if (rawBody.Length == 0)
            return null;

        if (hasSpace)
        {
            var collapsed = StripValidatedSpaceGrouping(rawBody);
            if (collapsed is null)
                return null;
            rawBody = collapsed;
        }

        var dotCount = 0;
        var commaCount = 0;
        var lastDot = -1;
        var lastComma = -1;
        for (var i = 0; i < rawBody.Length; i++)
        {
            if (rawBody[i] == '.')
            {
                dotCount++;
                lastDot = i;
            }
            else if (rawBody[i] == ',')
            {
                commaCount++;
                lastComma = i;
            }
        }

        if (dotCount + commaCount == 0)
            return AllAsciiDigits(rawBody) ? rawBody : null;

        if (dotCount > 0 && commaCount > 0)
        {
            if (!allowGrouping)
                return null;

            if (lastDot > lastComma)
            {
                // US format: 1,250.50
                if (dotCount != 1)
                    return null;
                var intPart = rawBody[..lastDot];
                var fracPart = rawBody[(lastDot + 1)..];
                var strippedInt = ValidateGroupedInteger(intPart, ',');
                return strippedInt is not null && AllAsciiDigits(fracPart)
                    ? string.Concat(strippedInt, ".", fracPart)
                    : null;
            }
            else
            {
                // European format: 1.250,50
                if (commaCount != 1)
                    return null;
                var intPart = rawBody[..lastComma];
                var fracPart = rawBody[(lastComma + 1)..];
                var strippedInt = ValidateGroupedInteger(intPart, '.');
                return strippedInt is not null && AllAsciiDigits(fracPart)
                    ? string.Concat(strippedInt, ".", fracPart)
                    : null;
            }
        }

        if (commaCount > 0)
        {
            if (commaCount == 1)
            {
                var before = rawBody[..lastComma];
                var after = rawBody[(lastComma + 1)..];
                if (!AllAsciiDigits(before) || !AllAsciiDigits(after))
                    return null;

                if (before.Length is >= 1 and <= 3 && before[0] != '0' && after.Length == 3)
                {
                    return allowGrouping ? string.Concat(before, after) : null;
                }

                return string.Concat(before, ".", after);
            }

            if (!allowGrouping)
                return null;

            return ValidateGroupedInteger(rawBody, ',');
        }

        if (dotCount == 1)
        {
            var before = rawBody[..lastDot];
            var after = rawBody[(lastDot + 1)..];
            if (before.Length == 0 && after.Length == 0)
                return null;
            return (AllAsciiDigitsAllowEmpty(before) && AllAsciiDigits(after)) ? rawBody : null;
        }

        if (!allowGrouping)
            return null;

        return ValidateGroupedInteger(rawBody, '.');
    }

    private static string? StripValidatedSpaceGrouping(string rawBody)
    {
        var lastDot = rawBody.LastIndexOf('.');
        var lastComma = rawBody.LastIndexOf(',');
        var decIdx = Math.Max(lastDot, lastComma);

        var intSection = decIdx >= 0 ? rawBody[..decIdx] : rawBody;
        var decSection = decIdx >= 0 ? rawBody[decIdx..] : string.Empty;

        if (decSection.Contains(' '))
            return null;

        var spaceParts = intSection.Split(' ', StringSplitOptions.None);
        if (spaceParts.Length <= 1)
            return rawBody;

        if (spaceParts[0].Length is < 1 or > 3 || !AllAsciiDigits(spaceParts[0]))
            return null;

        var sb = new StringBuilder(rawBody.Length);
        sb.Append(spaceParts[0]);
        for (var i = 1; i < spaceParts.Length; i++)
        {
            if (spaceParts[i].Length != 3 || !AllAsciiDigits(spaceParts[i]))
                return null;
            sb.Append(spaceParts[i]);
        }

        sb.Append(decSection);
        return sb.ToString();
    }

    private static string? ValidateGroupedInteger(string rawInt, char separator)
    {
        var parts = rawInt.Split(separator, StringSplitOptions.None);
        if (parts.Length <= 1)
            return AllAsciiDigits(rawInt) ? rawInt : null;

        if (parts[0].Length is < 1 or > 3 || parts[0][0] == '0' || !AllAsciiDigits(parts[0]))
            return null;

        var sb = new StringBuilder(rawInt.Length);
        sb.Append(parts[0]);
        for (var i = 1; i < parts.Length; i++)
        {
            if (parts[i].Length != 3 || !AllAsciiDigits(parts[i]))
                return null;
            sb.Append(parts[i]);
        }

        return sb.ToString();
    }

    private static bool AllAsciiDigits(string value)
    {
        if (value.Length == 0)
            return false;

        foreach (var ch in value)
        {
            if (ch is < '0' or > '9')
                return false;
        }

        return true;
    }

    private static bool AllAsciiDigitsAllowEmpty(string value)
    {
        foreach (var ch in value)
        {
            if (ch is < '0' or > '9')
                return false;
        }

        return true;
    }

    [GeneratedRegex(@"^[+-]?\d+(\.\d+)?[eE][+-]?\d+$", RegexOptions.Compiled)]
    private static partial Regex ScientificNotationRegex();
}
