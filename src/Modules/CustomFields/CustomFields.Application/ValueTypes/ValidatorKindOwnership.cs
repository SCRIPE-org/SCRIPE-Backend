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
        ILocalizer l
    )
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
                l["customFields.unsupportedValidatorKind", new { validatorKind = kind }]
            );
        }

        // D4: validators are Text-only. Reject a kind attached to
        // Number/Boolean/Date/Select.
        if (valueType != CustomFieldValueType.Text)
        {
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                l["customFields.validatorKindNotAllowed", new { valueType }]
            );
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
                l["customFields.validatorParamRequired", new { validatorKind = kind }]
            );
        }

        if (!requiresParam && hasParam)
        {
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                l["customFields.validatorParamNotAllowed", new { validatorKind = kind }]
            );
        }

        // Wave 2 Step 2.5 Task 7 / ruling R9 (CORRECTED post-implementation
        // to 7 countries, AE dropped -- see
        // ValidatorPresets.SupportedPostalCodeCountries's own "AE
        // CORRECTION" note for the full reasoning) -- PostalCode's own
        // SECOND definition-time gate, layered on top of the generic
        // presence/absence check just above (which only proves a param
        // exists at all, deliberately deferred here by Task 2 -- see that
        // task's own report). A non-blank PostalCode param must ALSO be a
        // country ValidatorPresets actually has a pattern for: v1 ships
        // exactly ValidatorPresets.SupportedPostalCodeCountries (EG, SA, US,
        // GB, DE, FR, CA -- seven, not eight). Three checks, in order:
        //
        // (1) AE gets its OWN dedicated rejection, checked FIRST and
        // reported with a DIFFERENT message than the generic one below. "XX"
        // is a typo an admin can fix by picking a real code off the list;
        // "AE" is a reasonable request that has no valid answer at all -- the
        // UAE has no national postal-code system, so there is nothing for
        // PostalCode to validate against it. The generic "not supported,
        // pick from EG/SA/US/GB/DE/FR/CA" message would technically still be
        // true for AE, but doesn't say WHY, and invites the admin to keep
        // guessing at country codes instead of leaving the field
        // unvalidated (which is the actually-correct fix here). Checked via
        // a dedicated case-insensitive equality, not through
        // ValidatorPresets.TryGetPostalCodePattern, since AE was
        // deliberately never added to that dictionary.
        //
        // (2) Shape: exactly two ASCII letters -- mirrors
        // GeoIpApplicationHelper.IsValidCountry's own shape check (length ==
        // 2, every character a letter), except ASCII-only
        // (char.IsAsciiLetter, not GeoIpApplicationHelper's Unicode-aware
        // char.IsLetter) because this task is explicit about "two ASCII
        // letters", and a Unicode-letter check would wrongly accept
        // non-ASCII letters no pattern here is keyed on.
        //
        // (3) Membership in ValidatorPresets.TryGetPostalCodePattern -- the
        // ONE country registry this preset uses (never
        // Core.Application.Helpers.CountryCurrencyMap, which is documented
        // signup-UX-only and would silently accept ~32 countries with no
        // pattern -- see ValidatorPresets.SupportedPostalCodeCountries's own
        // doc comment). Comparison is case-normalized inside
        // TryGetPostalCodePattern (ToUpperInvariant), so "eg" and "EG" take
        // the identical path through this gate, never two different
        // branches. Checks (2) and (3) together report ONE message naming
        // the supported list, so an admin can self-correct regardless of
        // which one they hit -- a malformed code and a well-formed-but-
        // unsupported one both have exactly one fix: pick a country from
        // that list.
        if (kind == ValidatorKind.PostalCode && hasParam)
        {
            var country = validatorParam!.Trim();

            if (string.Equals(country, "AE", StringComparison.OrdinalIgnoreCase))
            {
                return Error.Validation(
                    ErrorCodes.InvalidFormat,
                    l["customFields.postalCodeCountryUaeUnsupported"]
                );
            }

            var hasSupportedShape = country.Length == 2 && country.All(char.IsAsciiLetter);
            var isSupported =
                hasSupportedShape && ValidatorPresets.TryGetPostalCodePattern(country, out _);

            if (!isSupported)
            {
                return Error.Validation(
                    ErrorCodes.InvalidFormat,
                    l[
                        "customFields.postalCodeCountryUnsupported",
                        new
                        {
                            country = validatorParam,
                            supportedCountries = ValidatorPresets.SupportedPostalCodeCountriesDisplay,
                        }
                    ]
                );
            }
        }

        // Step 2.5 fix round, finding I-2 -- the SECOND half of Task 2's
        // disclosed carry-forward ("per-kind param SHAPE validation
        // (PostalCode country whitelist, NumericRange parseability) deferred
        // to T6/T7"). T7 closed the PostalCode half directly above; this
        // closes the range half, which was silently dropped between tasks.
        //
        // The generic presence check further up only proves a param exists at
        // all. Without the two checks below, an admin could save
        // NumericRange/"abc,def" -- accepted here, then rejecting 100% of
        // submitted values at value time with a generic message, leaving the
        // field permanently unsaveable for every end user and giving the one
        // person who could fix it no signal at all at configuration time. The
        // value-time behaviour was never wrong (R7 fail-closed holds); the
        // error simply surfaced to the wrong person at the wrong time.
        //
        // Deliberately reuses the SAME never-throwing pure parsers the
        // value-time runners call (TextValueTypeHandler.RunNumericRange /
        // RunLengthRange), so definition time and value time cannot drift
        // apart on what counts as a well-formed param -- the same "one shared
        // helper, never a hand-copy" discipline this whole class exists for.
        if (kind is ValidatorKind.NumericRange or ValidatorKind.LengthRange && hasParam)
        {
            bool parsed;
            bool hasAnyBound;

            if (kind == ValidatorKind.NumericRange)
            {
                parsed = ValidatorPresets.TryParseNumericRange(
                    validatorParam,
                    out var min,
                    out var max
                );
                hasAnyBound = min is not null || max is not null;
            }
            else
            {
                parsed = ValidatorPresets.TryParseLengthRange(
                    validatorParam,
                    out var min,
                    out var max
                );
                hasAnyBound = min is not null || max is not null;
            }

            if (!parsed)
            {
                return Error.Validation(
                    ErrorCodes.InvalidFormat,
                    l[
                        "customFields.validatorRangeParamInvalid",
                        new { validatorKind = kind, validatorParam }
                    ]
                );
            }

            // A param of "," parses SUCCESSFULLY -- both sides blank is the
            // parsers' legal "unbounded on this side" form, and one blank side
            // is a legitimate one-sided range. Both sides blank is not: it
            // leaves LengthRange accepting every value (a guard that cannot
            // fail) and NumericRange asserting only "is a number", while the
            // admin who configured it believes a range is enforced. That false
            // confidence is the same failure mode R9's AE correction rejected
            // earlier in this step, so reject it here rather than shipping a
            // validator that cannot say no.
            if (!hasAnyBound)
            {
                return Error.Validation(
                    ErrorCodes.Required,
                    l["customFields.validatorRangeParamHasNoBound", new { validatorKind = kind }]
                );
            }
        }

        return null;
    }
}
