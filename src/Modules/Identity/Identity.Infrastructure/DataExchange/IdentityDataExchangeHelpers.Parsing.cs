using System.Globalization;
using System.Net.Mail;
using Core.Application.DataExchange;
using Identity.Domain.Enums;

namespace Identity.Infrastructure.DataExchange;

/// <summary>
/// Strict spreadsheet parsing and enum normalization helpers for <see cref="IdentityDataExchangeHelpers"/>.
/// </summary>
internal static partial class IdentityDataExchangeHelpers
{
    /// <summary>
    /// Strictly parses a boolean spreadsheet value.
    /// </summary>
    public static bool TryParseBool(string? raw, out bool value) =>
        SpreadsheetValueNormalizer.TryParseBooleanStrict(raw, out value);

    /// <summary>
    /// Strictly parses a date-time value and normalizes it to UTC using the supplied time zone.
    /// </summary>
    public static bool TryParseUtcDateTime(
        string? raw,
        string? timeZoneId,
        out DateTime utcValue
    ) =>
        SpreadsheetValueNormalizer.TryParseDateTimeUtcStrict(
            raw,
            explicitFormat: null,
            sourceTimeZoneId: timeZoneId,
            out utcValue
        );

    /// <summary>
    /// Resolves an enum value by exact name or normalized token key.
    /// </summary>
    public static bool TryResolveEnum<TEnum>(string? raw, out TEnum value)
        where TEnum : struct, Enum
    {
        if (string.IsNullOrWhiteSpace(raw) || SpreadsheetValueNormalizer.IsNullPlaceholder(raw))
        {
            value = default;
            return false;
        }

        var trimmed = raw.Trim();
        if (Enum.TryParse(trimmed, ignoreCase: true, out value) && Enum.IsDefined(value))
            return true;

        var normalizedKey = SpreadsheetValueNormalizer.NormalizeTokenKey(trimmed);
        if (string.IsNullOrEmpty(normalizedKey))
        {
            value = default;
            return false;
        }

        foreach (var candidate in Enum.GetValues<TEnum>())
        {
            if (
                string.Equals(
                    SpreadsheetValueNormalizer.NormalizeTokenKey(candidate.ToString()),
                    normalizedKey,
                    StringComparison.Ordinal
                )
            )
            {
                value = candidate;
                return true;
            }
        }

        value = default;
        return false;
    }

    /// <summary>
    /// Normalizes and lowercases an email address, returning <see langword="null"/> for blank or null-placeholder inputs.
    /// </summary>
    public static string? NormalizeEmail(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw) || SpreadsheetValueNormalizer.IsNullPlaceholder(raw))
            return null;

        var normalized = SpreadsheetValueNormalizer.NormalizeEmailAddress(raw);
        return string.IsNullOrWhiteSpace(normalized) ? null : normalized.ToLowerInvariant();
    }

    /// <summary>
    /// Validates email syntax and maximum length after normalization.
    /// </summary>
    public static bool IsValidEmail(string? email, int maxLength = 200)
    {
        var normalized = NormalizeEmail(email);
        if (string.IsNullOrWhiteSpace(normalized) || normalized.Length > maxLength)
            return false;

        return MailAddress.TryCreate(normalized, out var addr)
            && string.Equals(addr.Address, normalized, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Normalizes a phone number, returning <see langword="null"/> for blank or null-placeholder inputs.
    /// </summary>
    public static string? NormalizePhone(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw) || SpreadsheetValueNormalizer.IsNullPlaceholder(raw))
            return null;

        var normalized = SpreadsheetValueNormalizer.NormalizePhoneNumber(raw);
        return string.IsNullOrWhiteSpace(normalized) ? null : normalized;
    }

    /// <summary>
    /// Validates phone number formatting, scientific-notation corruption, minimum digit count, and max length.
    /// </summary>
    public static bool TryValidatePhoneNumber(
        string? raw,
        int maxLength,
        out string errorCode,
        out string errorMessage
    )
    {
        if (string.IsNullOrWhiteSpace(raw) || SpreadsheetValueNormalizer.IsNullPlaceholder(raw))
        {
            errorCode = string.Empty;
            errorMessage = string.Empty;
            return true;
        }

        var digitsNormalized = SpreadsheetValueNormalizer.NormalizeDigits(raw);
        if (SpreadsheetValueNormalizer.LooksLikeScientificNotation(digitsNormalized))
        {
            errorCode = "SCIENTIFIC_NOTATION_CORRUPTION";
            errorMessage = $"Phone value '{raw}' appears corrupted into scientific notation.";
            return false;
        }

        var digitCount = digitsNormalized.Count(char.IsDigit);
        if (digitCount < 6)
        {
            errorCode = "INVALID_PHONE";
            errorMessage = $"Phone value '{raw}' must contain at least 6 digits.";
            return false;
        }

        var normalized = NormalizePhone(raw);
        if (string.IsNullOrWhiteSpace(normalized) || normalized.Length > maxLength)
        {
            errorCode = "MAX_LENGTH_EXCEEDED";
            errorMessage = $"Phone value '{raw}' exceeds maximum length of {maxLength}.";
            return false;
        }

        errorCode = string.Empty;
        errorMessage = string.Empty;
        return true;
    }

    /// <summary>
    /// Parses delimited role codes into a distinct case-insensitive list.
    /// </summary>
    public static IReadOnlyList<string> ParseRoleCodes(string? raw) => ParseDelimitedCodes(raw);

    /// <summary>
    /// Parses comma, semicolon, or pipe-delimited codes into a distinct case-insensitive list.
    /// </summary>
    public static IReadOnlyList<string> ParseDelimitedCodes(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return [];

        return raw.Split(
                [',', ';', '|'],
                StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries
            )
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    /// <summary>
    /// Formats a date-time value as a UTC string (<c>yyyy-MM-dd HH:mm:ss</c>).
    /// </summary>
    public static string FormatUtcTimestamp(DateTime value)
    {
        var utc =
            value.Kind == DateTimeKind.Utc ? value
            : value.Kind == DateTimeKind.Local ? value.ToUniversalTime()
            : DateTime.SpecifyKind(value, DateTimeKind.Utc);
        return utc.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Formats a nullable date-time value as a UTC string when present.
    /// </summary>
    public static string? FormatUtcTimestamp(DateTime? value) =>
        value.HasValue ? FormatUtcTimestamp(value.Value) : null;

    /// <summary>
    /// Attempts to parse a gender cell value into its integer <see cref="Gender"/> representation.
    /// </summary>
    public static bool TryParseGender(string? raw, out int? value)
    {
        if (string.IsNullOrWhiteSpace(raw) || SpreadsheetValueNormalizer.IsNullPlaceholder(raw))
        {
            value = null;
            return true;
        }

        if (TryResolveEnum<Gender>(raw, out var parsed))
        {
            value = (int)parsed;
            return true;
        }

        value = null;
        return false;
    }

    /// <summary>
    /// Formats an integer <see cref="Gender"/> value into its enum name.
    /// </summary>
    public static string? FormatGender(int? value) =>
        value.HasValue && Enum.IsDefined(typeof(Gender), value.Value)
            ? ((Gender)value.Value).ToString()
            : null;
}
