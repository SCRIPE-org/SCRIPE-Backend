using System.Globalization;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;

namespace CustomFields.Application.TypeChange;

/// <summary>
/// Pure value inspection and inverse conversion helpers for reconciling live post-conversion
/// <see cref="EntityFieldValue"/> rows during <see cref="RollbackFieldTypeChangeCommandHandler"/>.
/// </summary>
internal static class RollbackValueConversionHelper
{
    internal static bool IsValueEmpty(EntityFieldValue value) =>
        string.IsNullOrWhiteSpace(value.ValueText)
        && string.IsNullOrWhiteSpace(value.ValueLongText)
        && value.ValueNumber is null
        && value.ValueBoolean is null
        && value.ValueDate is null
        && value.ValueDateOnly is null
        && value.ValueOptionId is null;

    internal static EntityFieldValue CloneForDryRun(EntityFieldValue source) =>
        new()
        {
            Id = source.Id,
            TenantId = source.TenantId,
            EntityTypeKey = source.EntityTypeKey,
            OwnerEntityId = source.OwnerEntityId,
            FieldDefinitionId = source.FieldDefinitionId,
            FieldVersionId = source.FieldVersionId,
            ValueText = source.ValueText,
            ValueLongText = source.ValueLongText,
            ValueNumber = source.ValueNumber,
            ValueBoolean = source.ValueBoolean,
            ValueDate = source.ValueDate,
            ValueDateOnly = source.ValueDateOnly,
            ValueTimeZoneId = source.ValueTimeZoneId,
            ValueCurrencyCode = source.ValueCurrencyCode,
            ValueOptionId = source.ValueOptionId,
        };

    internal static RowConversionResult TryConvertPostConversionValue(
        EntityFieldValue value,
        CustomFieldValueType currentType,
        CustomFieldValueType priorType
    )
    {
        if (currentType == priorType || IsValueEmpty(value))
        {
            return RowConversionResult.Ok;
        }

        if (ValueTypeConversion.Classify(currentType, priorType) != ConversionKind.Impossible)
        {
            var converted = ValueTypeConversion.Convert(value, currentType, priorType, []);
            if (
                converted.Converted
                && priorType == CustomFieldValueType.Number
                && value.ValueNumber is { } number
                && !FitsNumeric18Scale6(number)
            )
            {
                return RowConversionResult.Failed(
                    "Value exceeds numeric(18,6) storage precision and cannot be stored without rounding or overflow."
                );
            }

            return converted;
        }

        // Exact inverses of forward conversions whose reverse stays off the general admin
        // forward allowlist (e.g. Percent/Rating bounds, LongText -> Number) so valid values
        // written after conversion migrate cleanly back while invalid values refuse rollback.
        return (currentType, priorType) switch
        {
            (CustomFieldValueType.LongText, CustomFieldValueType.Number) => TryParseIntoNumber(
                value,
                value.ValueLongText
            ),
            (CustomFieldValueType.Text, CustomFieldValueType.Percent) => TryParseBoundedNumber(
                value,
                value.ValueText,
                0m,
                100m,
                requireWhole: false,
                "Percent must be between 0 and 100."
            ),
            (CustomFieldValueType.Number, CustomFieldValueType.Percent) => CheckNumberRange(
                value.ValueNumber,
                0m,
                100m,
                requireWhole: false,
                "Percent must be between 0 and 100."
            ),
            (CustomFieldValueType.Text, CustomFieldValueType.Rating) => TryParseBoundedNumber(
                value,
                value.ValueText,
                1m,
                5m,
                requireWhole: true,
                "Rating must be a whole number between 1 and 5."
            ),
            (CustomFieldValueType.Number, CustomFieldValueType.Rating) => CheckNumberRange(
                value.ValueNumber,
                1m,
                5m,
                requireWhole: true,
                "Rating must be a whole number between 1 and 5."
            ),
            _ => RowConversionResult.Failed(
                $"No rollback conversion is defined from {currentType} to {priorType}."
            ),
        };
    }

    private static RowConversionResult TryParseIntoNumber(EntityFieldValue value, string? raw)
    {
        if (!TryParseStrictDecimal(raw, out var parsed))
        {
            return RowConversionResult.Failed("Value is not a valid number.");
        }

        if (!FitsNumeric18Scale6(parsed))
        {
            return RowConversionResult.Failed(
                "Value exceeds numeric(18,6) storage precision and cannot be stored without rounding or overflow."
            );
        }

        value.ValueNumber = parsed;
        value.ValueLongText = null;
        return RowConversionResult.Ok;
    }

    private static RowConversionResult TryParseBoundedNumber(
        EntityFieldValue value,
        string? raw,
        decimal min,
        decimal max,
        bool requireWhole,
        string rangeError
    )
    {
        if (!TryParseStrictDecimal(raw, out var parsed))
        {
            return RowConversionResult.Failed("Value is not a valid number.");
        }

        if (!FitsNumeric18Scale6(parsed))
        {
            return RowConversionResult.Failed(
                "Value exceeds numeric(18,6) storage precision and cannot be stored without rounding or overflow."
            );
        }

        var check = CheckNumberRange(parsed, min, max, requireWhole, rangeError);
        if (!check.Converted)
        {
            return check;
        }

        value.ValueNumber = parsed;
        value.ValueText = null;
        return RowConversionResult.Ok;
    }

    private static bool FitsNumeric18Scale6(decimal value) =>
        Math.Abs(decimal.Truncate(value)) < 1_000_000_000_000m
        && decimal.Round(value, 6, MidpointRounding.AwayFromZero) == value;

    private static RowConversionResult CheckNumberRange(
        decimal? number,
        decimal min,
        decimal max,
        bool requireWhole,
        string rangeError
    )
    {
        if (number is null)
        {
            return RowConversionResult.Ok;
        }

        if (
            number.Value < min
            || number.Value > max
            || (requireWhole && decimal.Truncate(number.Value) != number.Value)
        )
        {
            return RowConversionResult.Failed(rangeError);
        }

        return RowConversionResult.Ok;
    }

    private static bool TryParseStrictDecimal(string? text, out decimal parsed)
    {
        const NumberStyles Strict =
            NumberStyles.AllowLeadingWhite
            | NumberStyles.AllowTrailingWhite
            | NumberStyles.AllowLeadingSign
            | NumberStyles.AllowDecimalPoint;

        return decimal.TryParse(text, Strict, CultureInfo.InvariantCulture, out parsed);
    }
}
