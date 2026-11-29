using System.Globalization;
using System.Text.Json;

namespace CustomFields.Application.VisibilityRules;

/// <summary>
/// Represents the FieldVisibilityEvaluator type.
/// </summary>
public sealed partial class FieldVisibilityEvaluator
{
    /// <summary>
    /// Compares a runtime CLR operand with a JSON comparand for equality.
    /// Performs type-aware matching for booleans, numbers, dates, and strings.
    /// Fallback string comparisons are case-insensitive and trimmed.
    /// </summary>
    private static bool AreEqual(object? operand, JsonElement comparand)
    {
        if (operand is null)
        {
            return comparand.ValueKind is JsonValueKind.Null;
        }

        switch (comparand.ValueKind)
        {
            case JsonValueKind.True:
            case JsonValueKind.False:
            {
                var wanted = comparand.ValueKind == JsonValueKind.True;
                if (operand is bool actual)
                {
                    return actual == wanted;
                }
                return bool.TryParse(AsString(operand), out var parsed) && parsed == wanted;
            }

            case JsonValueKind.Number:
            {
                return TryAsDecimal(operand, out var actual)
                    && comparand.TryGetDecimal(out var wanted)
                    && actual == wanted;
            }

            case JsonValueKind.String:
            {
                var wantedText = comparand.GetString();
                if (wantedText is null)
                {
                    return false;
                }

                if (
                    TryAsDateTime(operand, out var actualDate)
                    && TryParseDateTime(wantedText, out var wantedDate)
                )
                {
                    return actualDate == wantedDate;
                }

                return string.Equals(
                    AsString(operand).Trim(),
                    wantedText.Trim(),
                    StringComparison.OrdinalIgnoreCase
                );
            }

            case JsonValueKind.Null:
                return false;

            default:
                return false;
        }
    }

    /// <summary>
    /// Attempts to compare two values that support ordering (numeric or date values).
    /// </summary>
    private static bool TryCompareOrdered(
        object? operand,
        JsonElement comparand,
        out int comparison
    )
    {
        comparison = 0;
        if (operand is null)
        {
            return false;
        }

        if (
            comparand.ValueKind == JsonValueKind.Number
            && TryAsDecimal(operand, out var actualNumber)
            && comparand.TryGetDecimal(out var wantedNumber)
        )
        {
            comparison = actualNumber.CompareTo(wantedNumber);
            return true;
        }

        if (
            comparand.ValueKind == JsonValueKind.String
            && TryAsDateTime(operand, out var actualDate)
            && TryParseDateTime(comparand.GetString(), out var wantedDate)
        )
        {
            comparison = actualDate.CompareTo(wantedDate);
            return true;
        }

        return false;
    }

    /// <summary>
    /// Formats an arbitrary runtime operand as an invariant string.
    /// </summary>
    private static string AsString(object operand) =>
        operand switch
        {
            string s => s,
            IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
            _ => operand.ToString() ?? string.Empty,
        };

    /// <summary>
    /// Attempts to convert an arbitrary runtime operand to a decimal value.
    /// </summary>
    private static bool TryAsDecimal(object operand, out decimal value)
    {
        switch (operand)
        {
            case decimal d:
                value = d;
                return true;
            case int i:
                value = i;
                return true;
            case long l:
                value = l;
                return true;
            case short s:
                value = s;
                return true;
            case double dbl:
                value = (decimal)dbl;
                return true;
            case float f:
                value = (decimal)f;
                return true;
            case bool:
                value = 0;
                return false;
            default:
                return decimal.TryParse(
                    AsString(operand),
                    NumberStyles.Any,
                    CultureInfo.InvariantCulture,
                    out value
                );
        }
    }

    /// <summary>
    /// Attempts to convert an arbitrary runtime operand to a UTC DateTime value.
    /// </summary>
    private static bool TryAsDateTime(object operand, out DateTime value)
    {
        switch (operand)
        {
            case DateTime dt:
                value = dt;
                return true;
            case DateOnly d:
                value = d.ToDateTime(TimeOnly.MinValue);
                return true;
            case DateTimeOffset dto:
                value = dto.UtcDateTime;
                return true;
            default:
                value = default;
                return operand is string text && TryParseDateTime(text, out value);
        }
    }

    /// <summary>
    /// Attempts to parse an ISO/roundtrip formatted date string into an invariant DateTime.
    /// </summary>
    private static bool TryParseDateTime(string? text, out DateTime value)
    {
        value = default;
        return !string.IsNullOrWhiteSpace(text)
            && DateTime.TryParse(
                text,
                CultureInfo.InvariantCulture,
                DateTimeStyles.RoundtripKind | DateTimeStyles.AllowWhiteSpaces,
                out value
            );
    }
}
