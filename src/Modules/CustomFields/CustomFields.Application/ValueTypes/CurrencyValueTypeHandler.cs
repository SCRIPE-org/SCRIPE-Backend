using System.Globalization;
using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;

namespace CustomFields.Application.ValueTypes;

/// <summary>
/// Handles monetary amounts paired with ISO 4217 currency codes.
/// Stores the amount in <c>ValueNumber</c> as decimal(18,6) and the currency code
/// in <c>ValueCurrencyCode</c> (max length 3).
/// </summary>
public sealed partial class CurrencyValueTypeHandler : IValueTypeHandler
{
    private readonly ILocalizer _l;

    public CurrencyValueTypeHandler(ILocalizer localizer) => _l = localizer;

    public CustomFieldValueType Type => CustomFieldValueType.Currency;

    /// <summary>
    /// Configures the descriptor for frontend form rendering.
    /// Reuses the standard number input control for the amount with a companion currency selector.
    /// </summary>
    public ValueTypeDescriptor Descriptor =>
        new(
            LabelKey: "customField.valueTypes.currency",
            BadgeVariant: "info",
            HasPlaceholder: true,
            HasOptions: false,
            FieldConfigType: "number"
        );

    /// <summary>
    /// Validates that the amount parses to a valid decimal and that the currency code
    /// conforms to the standard 3-letter uppercase ASCII ISO 4217 format.
    /// </summary>
    public Result<object?> Validate(object? scalar, CustomField definition)
    {
        var input = scalar as CurrencyInput ?? new CurrencyInput(null, null);

        if (!TryToDecimal(input.Amount, out var amount))
        {
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                _l["customFields.values.currencyAmountExpected", new { key = definition.Key }]
            );
        }

        if (!IsValidCurrencyCode(input.CurrencyCode))
        {
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                _l["customFields.values.currencyCodeInvalid", new { key = definition.Key }]
            );
        }

        return (object?)new CurrencyValue(amount, input.CurrencyCode);
    }

    /// <summary>
    /// Writes the amount to <c>ValueNumber</c> and the currency code to <c>ValueCurrencyCode</c>,
    /// ensuring all unrelated value columns are cleared to maintain data integrity.
    /// </summary>
    public void Write(object? validatedScalar, ValueColumnWriter columns)
    {
        var value = validatedScalar as CurrencyValue;
        columns.SetValueText(null);
        columns.SetValueNumber(value?.Amount);
        columns.SetValueBoolean(null);
        columns.SetValueDate(null);
        columns.SetValueDateOnly(null);
        columns.SetValueTimeZoneId(null);
        columns.SetValueLongText(null);
        columns.SetValueCurrencyCode(value?.CurrencyCode);
        columns.SetValueTargetEntityTypeKey(null);
        columns.SetValueTargetEntityId(null);
    }

    /// <summary>
    /// Projects the stored columns into a <see cref="CurrencyValue"/> object.
    /// Returns null if <c>ValueNumber</c> is null.
    /// </summary>
    public object? Project(ValueColumnReader columns) =>
        columns.ValueNumber is { } amount
            ? new CurrencyValue(amount, columns.ValueCurrencyCode)
            : null;

    /// <summary>
    /// Parses supported CLR numeric types and invariant numeric strings to decimal.
    /// </summary>
    private static bool TryToDecimal(object? scalar, out decimal value)
    {
        switch (scalar)
        {
            case decimal d:
                value = d;
                return true;
            case double db:
                value = (decimal)db;
                return true;
            case int i:
                value = i;
                return true;
            case string s
                when decimal.TryParse(
                    s,
                    NumberStyles.Any,
                    CultureInfo.InvariantCulture,
                    out var parsed
                ):
                value = parsed;
                return true;
            default:
                value = default;
                return false;
        }
    }

    /// <summary>
    /// Checks that the candidate code is an exact 3-character uppercase ASCII alphabetic string.
    /// </summary>
    private static bool IsValidCurrencyCode(string? candidate) =>
        candidate is { Length: 3 }
        && candidate[0] is >= 'A' and <= 'Z'
        && candidate[1] is >= 'A' and <= 'Z'
        && candidate[2] is >= 'A' and <= 'Z';
}
