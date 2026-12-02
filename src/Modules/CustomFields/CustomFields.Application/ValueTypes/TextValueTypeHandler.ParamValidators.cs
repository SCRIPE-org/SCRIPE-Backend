using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Application.Helpers;
using CustomFields.Domain.Entities;

namespace CustomFields.Application.ValueTypes;

/// <summary>
/// Represents the TextValueTypeHandler type.
/// </summary>
public sealed partial class TextValueTypeHandler
{
    /// <summary>
    /// Checks numeric range from ValidatorParam "{min},{max}".
    /// </summary>
    private Error? RunNumericRange(string text, CustomField definition)
    {
        if (
            !ValidatorPresets.TryParseNumericRange(
                definition.ValidatorParam,
                out var min,
                out var max
            )
        )
        {
            return NumericRangeError(definition);
        }

        if (!ValidatorPresets.TryParseNumericRangeValue(text, out var value))
        {
            return NumericRangeError(definition);
        }

        if ((min is { } lo && value < lo) || (max is { } hi && value > hi))
        {
            return NumericRangeError(definition);
        }

        return null;
    }

    private Error NumericRangeError(CustomField definition) =>
        Error.Validation(
            ErrorCodes.Range,
            _l["customFields.values.numericRangeInvalid", new { key = definition.Key }]
        );

    /// <summary>
    /// Checks character length range from ValidatorParam "{min},{max}".
    /// </summary>
    private Error? RunLengthRange(string text, CustomField definition)
    {
        if (
            !ValidatorPresets.TryParseLengthRange(
                definition.ValidatorParam,
                out var min,
                out var max
            )
        )
        {
            return Error.Validation(
                ErrorCodes.MaxLength,
                _l["customFields.values.lengthRangeInvalid", new { key = definition.Key }]
            );
        }

        if (max is { } maxLen && text.Length > maxLen)
        {
            return Error.Validation(
                ErrorCodes.MaxLength,
                _l[
                    "customFields.values.lengthRangeTooLong",
                    new { key = definition.Key, max = maxLen }
                ]
            );
        }

        if (min is { } minLen && text.Length < minLen)
        {
            return Error.Validation(
                ErrorCodes.MinLength,
                _l[
                    "customFields.values.lengthRangeTooShort",
                    new { key = definition.Key, min = minLen }
                ]
            );
        }

        return null;
    }

    /// <summary>
    /// Checks membership in newline-delimited options in ValidatorParam.
    /// </summary>
    private Error? RunOneOfList(string text, CustomField definition)
    {
        var allowed = CustomFieldOptionsParser.ParseOptions(definition.ValidatorParam);
        if (!allowed.Contains(text, StringComparer.Ordinal))
        {
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                _l["customFields.values.oneOfListInvalid", new { key = definition.Key }]
            );
        }

        return null;
    }

    /// <summary>
    /// Checks whether text contains substring in ValidatorParam.
    /// </summary>
    private Error? RunWildcardContains(string text, CustomField definition)
    {
        var param = definition.ValidatorParam;
        if (string.IsNullOrEmpty(param) || !text.Contains(param, StringComparison.Ordinal))
        {
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                _l["customFields.values.wildcardContainsInvalid", new { key = definition.Key }]
            );
        }

        return null;
    }

    /// <summary>
    /// Checks whether text starts with prefix in ValidatorParam.
    /// </summary>
    private Error? RunWildcardStartsWith(string text, CustomField definition)
    {
        var param = definition.ValidatorParam;
        if (string.IsNullOrEmpty(param) || !text.StartsWith(param, StringComparison.Ordinal))
        {
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                _l["customFields.values.wildcardStartsWithInvalid", new { key = definition.Key }]
            );
        }

        return null;
    }
}
