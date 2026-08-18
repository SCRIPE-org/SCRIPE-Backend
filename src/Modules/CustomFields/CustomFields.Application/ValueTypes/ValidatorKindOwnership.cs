using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Domain.Enums;

namespace CustomFields.Application.ValueTypes;

/// <summary>
/// Wave 2 Step 2.5 Task 2: the ONE definition-time gate deciding whether a
/// <see cref="ValidatorKind"/> may legally be attached to a
/// <see cref="CustomFields.Domain.Entities.CustomField"/> -- modelled on
/// <see cref="SelectOptionsOwnership"/>'s "one shared helper, never a
/// hand-copy per call site" shape (SelectOptionsOwnership.cs:51-92), and
/// backed by the same kind of pinning drift test
/// (CustomFieldValidatorOwnershipDriftTests, sibling to
/// CustomFieldOptionsOwnershipDriftTests).
///
/// Unlike SelectOptionsOwnership, this is NOT an extension method on
/// IValueTypeHandlerRegistry -- there is no registry entry for
/// ValidatorKind (it is not a CustomFieldValueType), so membership is
/// checked with the CLR's own <see cref="Enum.IsDefined{TEnum}"/> instead
/// of the module's TryGet-a-handler pattern. Precedent for that exact
/// substitution: ProcessPaymobWebhookCommandHandler.cs:456,
/// ResumeSignupSessionQueryHandler.cs:54.
///
/// Both CreateCustomFieldCommandHandler and UpdateCustomFieldCommandHandler
/// call this. Create passes request.ValueType (the value type has no
/// server-side row yet); Update MUST pass entity.ValueType, never
/// request.ValueType -- UpdateCustomFieldCommand carries no ValueType
/// property at all, precisely so an update can never trust a client-supplied
/// value type for this decision (the edit form's hidden valueType field
/// exists only to drive the client's own isVisible logic, not as a source of
/// truth for this gate).
/// </summary>
public static class ValidatorKindOwnership
{
    /// <summary>
    /// The 6 ValidatorKind members whose value-time behaviour is driven by
    /// CustomField.ValidatorParam. The complementary 7 (Iban,
    /// EgyptianNationalId, SaudiNationalId, EmiratiNationalId, Imei,
    /// SwiftBic, VehiclePlate) are fixed-format and must NOT carry a param.
    /// See ValidatorKind's own doc comment for the authoritative split --
    /// 7 non-parameterized / 6 parameterized, not the 5/8 an earlier research
    /// pass mis-derived from the ruling doc's prose (fact sheet §0 C1).
    /// </summary>
    private static readonly HashSet<ValidatorKind> ParameterizedKinds =
    [
        ValidatorKind.PostalCode,
        ValidatorKind.NumericRange,
        ValidatorKind.LengthRange,
        ValidatorKind.OneOfList,
        ValidatorKind.WildcardContains,
        ValidatorKind.WildcardStartsWith,
    ];

    /// <summary>
    /// The ONE shared "may this validator legally be attached to this field"
    /// check. Returns null when the submission is valid (including the
    /// always-legal case of clearing/never setting a validator), a
    /// validation Error otherwise; callers convert via Result's (and
    /// Result&lt;T&gt;'s) implicit operator from Error.
    /// </summary>
    public static Error? ValidateValidator(
        CustomFieldValueType valueType,
        ValidatorKind? validatorKind,
        string? validatorParam,
        ILocalizer l)
    {
        if (validatorKind is not { } kind)
        {
            // Clearing (or never setting) a validator is always legal, on any
            // value type -- there is nothing to gate.
            return null;
        }

        // JsonStringEnumConverter is registered with no arguments
        // (ServiceExtensions.cs), so AllowIntegerValues defaults to true and
        // an out-of-range integer like {"validatorKind": 999} deserializes
        // cleanly onto this nullable enum and reaches this method untouched.
        // A switch/dispatch with no explicit rejecting check here would fail
        // OPEN (silently apply no validator), which violates S-1. Reject it
        // explicitly, the same way the module's other client-supplied-enum
        // gate does (CreateCustomFieldCommandHandler.cs:92-97), just via
        // Enum.IsDefined instead of a registry TryGet -- there is no
        // registry for ValidatorKind.
        if (!Enum.IsDefined(kind))
        {
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                l["customFields.unsupportedValidatorKind", new { validatorKind = kind }]);
        }

        // D4: validators are Text-only. Reject a kind attached to
        // Number/Boolean/Date/Select.
        if (valueType != CustomFieldValueType.Text)
        {
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                l["customFields.validatorKindNotAllowed", new { valueType }]);
        }

        // IsNullOrWhiteSpace, never == null or == "": Oracle coerces an
        // empty-string write to NULL, so a check that only recognizes the
        // literal null form holds on PostgreSql/SqlServer and silently
        // breaks on Oracle after a round-trip.
        var hasParam = !string.IsNullOrWhiteSpace(validatorParam);
        var requiresParam = ParameterizedKinds.Contains(kind);

        if (requiresParam && !hasParam)
        {
            return Error.Validation(
                ErrorCodes.Required,
                l["customFields.validatorParamRequired", new { validatorKind = kind }]);
        }

        if (!requiresParam && hasParam)
        {
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                l["customFields.validatorParamNotAllowed", new { validatorKind = kind }]);
        }

        // Wave 2 Step 2.5 Task 7 / ruling R9 -- PostalCode's own SECOND
        // definition-time gate, layered on top of the generic
        // presence/absence check just above (which only proves a param
        // exists at all, deliberately deferred here by Task 2 -- see that
        // task's own report). A non-blank PostalCode param must ALSO be a
        // country ValidatorPresets actually has a pattern for: v1 ships
        // exactly ValidatorPresets.SupportedPostalCodeCountries (EG, SA, AE,
        // US, GB, DE, FR, CA). Two components, both required: (1) exactly
        // two ASCII letters -- mirrors GeoIpApplicationHelper.IsValidCountry's
        // own shape check (length == 2, every character a letter), except
        // ASCII-only (char.IsAsciiLetter, not GeoIpApplicationHelper's
        // Unicode-aware char.IsLetter) because this task is explicit about
        // "two ASCII letters", and a Unicode-letter check would wrongly
        // accept non-ASCII letters no pattern here is keyed on; (2)
        // membership in ValidatorPresets.TryGetPostalCodePattern -- the ONE
        // country registry this preset uses (never
        // Core.Application.Helpers.CountryCurrencyMap, which is documented
        // signup-UX-only and would silently accept ~32 countries with no
        // pattern -- see ValidatorPresets.SupportedPostalCodeCountries's own
        // doc comment). Comparison is case-normalized inside
        // TryGetPostalCodePattern (ToUpperInvariant), so "eg" and "EG" take
        // the identical path through this gate, never two different
        // branches. Both failure axes report the SAME message, naming the
        // supported list, so an admin can self-correct regardless of which
        // one they hit -- a malformed code and a well-formed-but-unsupported
        // one both have exactly one fix: pick a country from that list.
        if (kind == ValidatorKind.PostalCode && hasParam)
        {
            var country = validatorParam!.Trim();
            var hasSupportedShape = country.Length == 2 && country.All(char.IsAsciiLetter);
            var isSupported = hasSupportedShape && ValidatorPresets.TryGetPostalCodePattern(country, out _);

            if (!isSupported)
            {
                return Error.Validation(
                    ErrorCodes.InvalidFormat,
                    l["customFields.postalCodeCountryUnsupported",
                        new
                        {
                            country = validatorParam,
                            supportedCountries = ValidatorPresets.SupportedPostalCodeCountriesDisplay,
                        }]);
            }
        }

        return null;
    }
}
