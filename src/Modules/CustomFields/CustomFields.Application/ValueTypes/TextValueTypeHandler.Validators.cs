using System.Text.RegularExpressions;
using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;

namespace CustomFields.Application.ValueTypes;

/// <summary>
/// Represents the TextValueTypeHandler type.
/// </summary>
public sealed partial class TextValueTypeHandler
{
    /// <summary>
    /// Per-kind length ceiling, checked BEFORE that kind's pattern ever runs.
    /// </summary>
    private static int? MaxLengthFor(ValidatorKind kind) =>
        kind switch
        {
            ValidatorKind.SwiftBic => ValidatorPresets.SwiftBicMaxLength,
            ValidatorKind.Iban => ValidatorPresets.IbanMaxLength,
            ValidatorKind.Imei => ValidatorPresets.ImeiMaxLength,
            ValidatorKind.VehiclePlate => ValidatorPresets.VehiclePlateMaxLength,
            ValidatorKind.EgyptianNationalId => ValidatorPresets.EgyptianNationalIdMaxLength,
            ValidatorKind.SaudiNationalId => ValidatorPresets.SaudiNationalIdMaxLength,
            ValidatorKind.EmiratiNationalId => ValidatorPresets.EmiratiNationalIdMaxLength,
            ValidatorKind.PostalCode => ValidatorPresets.PostalCodeMaxLength,
            _ => null,
        };

    /// <summary>
    /// Exhaustive dispatch, covering all 13 kinds.
    /// </summary>
    private Error? RunValidator(ValidatorKind kind, string text, CustomField definition) =>
        kind switch
        {
            ValidatorKind.SwiftBic => MatchPattern(
                ValidatorPresets.SwiftBicPattern,
                text,
                definition,
                kind,
                "customFields.values.swiftBicInvalid"
            ),

            ValidatorKind.Iban => MatchPatternWithChecksum(
                ValidatorPresets.IbanPattern,
                ValidatorPresets.IsValidIbanChecksum,
                text,
                definition,
                kind,
                "customFields.values.ibanInvalid"
            ),

            ValidatorKind.Imei => MatchPatternWithChecksum(
                ValidatorPresets.ImeiPattern,
                ValidatorPresets.IsValidImeiChecksum,
                text,
                definition,
                kind,
                "customFields.values.imeiInvalid"
            ),

            ValidatorKind.VehiclePlate => MatchPattern(
                ValidatorPresets.VehiclePlatePattern,
                text,
                definition,
                kind,
                "customFields.values.vehiclePlateInvalid"
            ),

            ValidatorKind.EgyptianNationalId => MatchPattern(
                ValidatorPresets.EgyptianNationalIdPattern,
                text,
                definition,
                kind,
                "customFields.values.egyptianNationalIdInvalid"
            ),

            ValidatorKind.SaudiNationalId => MatchPatternWithChecksum(
                ValidatorPresets.SaudiNationalIdPattern,
                ValidatorPresets.IsValidSaudiNationalIdChecksum,
                text,
                definition,
                kind,
                "customFields.values.saudiNationalIdInvalid"
            ),

            ValidatorKind.EmiratiNationalId => MatchPattern(
                ValidatorPresets.EmiratiNationalIdPattern,
                text,
                definition,
                kind,
                "customFields.values.emiratiNationalIdInvalid"
            ),

            ValidatorKind.PostalCode => RunPostalCode(text, definition),

            ValidatorKind.NumericRange => RunNumericRange(text, definition),
            ValidatorKind.LengthRange => RunLengthRange(text, definition),
            ValidatorKind.OneOfList => RunOneOfList(text, definition),
            ValidatorKind.WildcardContains => RunWildcardContains(text, definition),
            ValidatorKind.WildcardStartsWith => RunWildcardStartsWith(text, definition),

            _ => Error.Validation(
                ErrorCodes.InvalidFormat,
                _l["customFields.unsupportedValidatorKind", new { validatorKind = kind }]
            ),
        };

    /// <summary>
    /// Runs one compiled, timed pattern and fails closed on either outcome: no match, or timeout.
    /// </summary>
    private Error? MatchPattern(
        Regex pattern,
        string text,
        CustomField definition,
        ValidatorKind kind,
        string failureMessageKey
    )
    {
        try
        {
            return pattern.IsMatch(text)
                ? null
                : Error.Validation(
                    ErrorCodes.InvalidFormat,
                    _l[failureMessageKey, new { key = definition.Key }]
                );
        }
        catch (RegexMatchTimeoutException ex)
        {
            return TimedOutError(ex, definition, kind);
        }
    }

    /// <summary>
    /// Shape pattern match followed by a checksum function gate.
    /// </summary>
    private Error? MatchPatternWithChecksum(
        Regex shapePattern,
        Func<string, bool> checksum,
        string text,
        CustomField definition,
        ValidatorKind kind,
        string failureMessageKey
    )
    {
        bool shapeMatches;
        try
        {
            shapeMatches = shapePattern.IsMatch(text);
        }
        catch (RegexMatchTimeoutException ex)
        {
            return TimedOutError(ex, definition, kind);
        }

        if (!shapeMatches || !checksum(text))
        {
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                _l[failureMessageKey, new { key = definition.Key }]
            );
        }

        return null;
    }

    /// <summary>
    /// Looks up country-specific pattern and runs it through timed pattern matcher.
    /// </summary>
    private Error? RunPostalCode(string text, CustomField definition)
    {
        if (!ValidatorPresets.TryGetPostalCodePattern(definition.ValidatorParam, out var pattern))
        {
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                _l["customFields.values.postalCodeInvalid", new { key = definition.Key }]
            );
        }

        return MatchPattern(
            pattern!,
            text,
            definition,
            ValidatorKind.PostalCode,
            "customFields.values.postalCodeInvalid"
        );
    }
}
