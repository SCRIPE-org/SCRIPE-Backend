using System.Text.Json;

namespace CustomFields.Application.ValueTypes;

/// <summary>
/// Represents the CurrencyValueTypeHandler type.
/// </summary>
public sealed partial class CurrencyValueTypeHandler
{
    /// <summary>
    /// Extracts the two-piece currency payload: amount (decimal) and ISO 4217 currency code.
    /// Wire shape is a JSON object: { "amount": 100.50, "currencyCode": "USD" }.
    ///
    /// Bare numbers/strings are rejected because currency values require both an amount and a currency unit.
    /// Direct in-process construction via <see cref="CurrencyInput"/> is supported.
    /// </summary>
    public (object? Scalar, bool WasExtractable) Parse(object? raw)
    {
        if (raw is null)
        {
            return (null, true);
        }

        if (raw is CurrencyInput direct)
        {
            return (direct, true);
        }

        if (raw is not JsonElement element)
        {
            return (null, false);
        }

        if (element.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
        {
            return (null, true);
        }

        if (element.ValueKind != JsonValueKind.Object)
        {
            return (null, false);
        }

        var (amount, amountExtractable) = element.TryGetProperty("amount", out var amountElement)
            ? ValueTypeParsing.ExtractScalar(amountElement)
            : (null, true);
        if (!amountExtractable)
        {
            return (null, false);
        }

        if (
            !element.TryGetProperty("currencyCode", out var codeElement)
            || codeElement.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined
        )
        {
            return (new CurrencyInput(amount, null), true);
        }

        if (codeElement.ValueKind != JsonValueKind.String)
        {
            return (null, false);
        }

        return (new CurrencyInput(amount, codeElement.GetString()), true);
    }

    /// <summary>
    /// Checks whether both the amount and currency code are absent.
    /// A half-blank submission (e.g. amount without currency code) is not considered empty;
    /// it falls through to <see cref="Validate"/> to produce a clear error for the user.
    /// </summary>
    public bool IsEmpty(object? scalar)
    {
        if (scalar is null)
        {
            return true;
        }

        if (scalar is not CurrencyInput input)
        {
            return false;
        }

        var amountMissing =
            input.Amount is null || (input.Amount is string s && string.IsNullOrWhiteSpace(s));
        var codeMissing = string.IsNullOrWhiteSpace(input.CurrencyCode);
        return amountMissing && codeMissing;
    }
}

/// <summary>
/// Parsed input payload for a currency value prior to validation.
/// Holds the raw amount scalar and the submitted currency code string.
/// </summary>
public sealed record CurrencyInput(object? Amount, string? CurrencyCode);

/// <summary>
/// Validated monetary value pair comprising an amount and an ISO 4217 currency code.
/// Persisted in <c>ValueNumber</c> and <c>ValueCurrencyCode</c>.
/// </summary>
public sealed record CurrencyValue(decimal Amount, string? CurrencyCode);
