using System.Globalization;
using System.Text.Json;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Scheduling;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;

namespace CustomFields.Application.ValueTypes;

/// <summary>
/// Wave 3.1 Task 7 (ruling R7). DateTime is a UTC instant PLUS a per-value
/// IANA zone id -- writes both <c>ValueDate</c> and <c>ValueTimeZoneId</c>.
/// Unlike Date (Task 6), DateTime is a brand-new enum member with zero
/// pre-existing rows, so -- unlike <see cref="DateValueTypeHandler"/> --
/// there is no transition-window residue to fall back to on read: every row
/// this handler ever projects was written by this handler.
///
/// The zone is REQUIRED, not optional, once any value is submitted (see
/// Validate's own doc comment) -- a DateTime with an instant but no zone
/// would be indistinguishable from the plain UTC-timestamp behaviour that
/// predates this type, which defeats the entire reason DateTime exists as a
/// type separate from Date/Text. IsEmpty is the only place a fully blank
/// submission (no instant AND no zone) is let through as "nothing to save",
/// per this module's "Validate is never called when IsEmpty returns true"
/// rule -- see IsEmpty's own doc comment for why a HALF-blank submission
/// (one piece present, the other missing) must NOT read as empty.
/// </summary>
public sealed class DateTimeValueTypeHandler : IValueTypeHandler
{
    private readonly ILocalizer _l;

    public DateTimeValueTypeHandler(ILocalizer localizer) => _l = localizer;

    public CustomFieldValueType Type => CustomFieldValueType.DateTime;

    /// <summary>
    /// Mirrors the intended VALUE_TYPE_CATALOG.DateTime entry (Wave 3.1
    /// frontend Task 10/12). HasPlaceholder: false per R7/design-spec -- this
    /// is the exact case Task 1's rewrite of the old
    /// `HasPlaceholder == (Type is not Boolean/Date)` identity formula was
    /// built for: DateTime is neither Boolean nor Date, so the OLD formula
    /// would have computed HasPlaceholder = true here and shipped a silently
    /// wrong Descriptor with no failing test. FieldConfigType "datetime" is a
    /// real, already-existing SCRIPE-Frontend generic-form.tsx field type
    /// (rendered as an HTML "datetime-local" input, same file, same
    /// precedent LongText's Task 5 set for "textarea": reuse a real frontend
    /// concept, don't invent one).
    /// </summary>
    public ValueTypeDescriptor Descriptor =>
        new(
            LabelKey: "customField.valueTypes.dateTime",
            BadgeVariant: "warning",
            HasPlaceholder: false,
            HasOptions: false,
            FieldConfigType: "datetime"
        );

    /// <summary>
    /// DateTime's wire payload carries two pieces of information -- the
    /// instant and the zone id -- so, per ruling R9.3's reasoning for
    /// MultiSelect's array payload (applied here to DateTime's object
    /// payload), this handler does NOT delegate to
    /// <see cref="ValueTypeParsing.ExtractScalar"/>: that helper fails closed
    /// on <c>JsonValueKind.Object</c> by design, and a two-piece value has no
    /// single-scalar wire shape to extract in the first place.
    ///
    /// Chosen shape: <c>{ "value": &lt;instant&gt;, "timeZoneId": &lt;IANA id&gt; }</c>
    /// -- a JSON object with a "value" property (the instant, same JSON
    /// shapes ExtractScalar already accepts for a bare scalar: string,
    /// number, bool, null) and a "timeZoneId" string property. "timeZoneId"
    /// is not invented for this handler: it mirrors
    /// <see cref="EntityFieldValue.ValueTimeZoneId"/>'s own name and the
    /// "TimeZoneId" request-field name this codebase already uses for other
    /// local-time submissions (ResourceSchedulingBooking's
    /// CreateAvailabilityExceptionCommand/DefineAvailabilityCommand,
    /// FacilityOperations' FacilityResourceProfileValidation). A single
    /// combined string (e.g. an RFC 9557 <c>2026-08-18T10:30:00Z[Africa/Cairo]</c>
    /// extended form) was considered and rejected: it would still need
    /// hand-rolled splitting on every read AND write, buys no validation
    /// benefit over two named JSON properties, and this codebase's own
    /// convention for "local value + its zone" is already two separate
    /// fields, not one encoded string.
    ///
    /// The inner "value" property is unwrapped via ExtractScalar (reused,
    /// not re-implemented) since it is itself a plain scalar once isolated
    /// from the envelope object. Direct CLR construction (tests, in-process
    /// callers) is accepted as a <see cref="DateTimeZoneInput"/> passed
    /// straight through, the same "raw CLR primitives ... the handler
    /// unwraps either" convention SaveEntityCustomFieldValuesCommand's own
    /// doc comment describes for the five scalar types.
    /// </summary>
    public (object? Scalar, bool WasExtractable) Parse(object? raw)
    {
        if (raw is null)
        {
            return (null, true);
        }

        if (raw is DateTimeZoneInput direct)
        {
            return (direct, true);
        }

        if (raw is not JsonElement element)
        {
            // Some other CLR shape entirely (e.g. a bare string/number the
            // way a scalar type would receive it) -- DateTime has no
            // single-scalar wire shape, so this can never be a valid payload.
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

        var (instant, instantExtractable) = element.TryGetProperty("value", out var valueElement)
            ? ValueTypeParsing.ExtractScalar(valueElement)
            : (null, true);
        if (!instantExtractable)
        {
            return (null, false);
        }

        if (
            !element.TryGetProperty("timeZoneId", out var zoneElement)
            || zoneElement.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined
        )
        {
            return (new DateTimeZoneInput(instant, null), true);
        }

        if (zoneElement.ValueKind != JsonValueKind.String)
        {
            // A non-string timeZoneId can never be a valid IANA id -- fail
            // closed the same way ExtractScalar fails closed on a shape it
            // cannot represent, rather than coercing a JSON number/object
            // into nonsense and letting TimeZoneContext.Create reject it late.
            return (null, false);
        }

        return (new DateTimeZoneInput(instant, zoneElement.GetString()), true);
    }

    /// <summary>
    /// "Empty" means BOTH pieces are missing -- neither an instant nor a
    /// zone was submitted. A HALF-blank scalar (an instant with no zone, or
    /// a zone with no instant) is deliberately NOT empty: this module's own
    /// rule is that Validate is never called when IsEmpty returns true, so
    /// treating a half-blank submission as "empty" would silently skip
    /// Validate and either drop a genuinely-entered instant with no error, or
    /// persist a zone-less write -- exactly the "collapses into plain
    /// timestamp behaviour" failure mode Validate's required-zone check
    /// exists to catch. Only a fully-blank submission reaches this
    /// short-circuit; anything else falls through to Validate, which rejects
    /// it explicitly and loudly.
    /// </summary>
    public bool IsEmpty(object? scalar)
    {
        if (scalar is null)
        {
            return true;
        }

        if (scalar is not DateTimeZoneInput input)
        {
            // Parse never returns any other non-null shape for this type --
            // treat defensively as not-empty so Validate gets the chance to
            // reject it explicitly instead of this method silently waving an
            // unrecognized shape through as "nothing to save".
            return false;
        }

        var instantMissing =
            input.Value is null || (input.Value is string s && string.IsNullOrWhiteSpace(s));
        var zoneMissing = string.IsNullOrWhiteSpace(input.TimeZoneId);
        return instantMissing && zoneMissing;
    }

    /// <summary>
    /// The zone is REQUIRED once IsEmpty has let a scalar through (Decision 1
    /// in this task's report). Enforced for free by
    /// <see cref="TimeZoneContext.Create"/>'s own null/blank check -- no
    /// separate hand-rolled "is the zone present" gate is added here, so
    /// there is exactly one code path (and one error) for "zone missing" and
    /// "zone present but not a recognized IANA id". Reuses
    /// Core.Application.Scheduling.TimeZoneContext.Create per R7 -- never
    /// TimeZoneInfo.FindSystemTimeZoneById directly and never a hand-rolled
    /// zone list. Propagates TimeZoneContext's Result verbatim, the same
    /// call-and-propagate shape as the one other in-repo caller that does
    /// this without rewrapping the error,
    /// FacilityResourceProfileValidation.BuildOperatingPolicy
    /// (Venue.Application) -- including that helper's own
    /// English-only validation text (TimeZoneContext does not route its
    /// error messages through ILocalizer). See this task's report for that
    /// as a stated, known limitation rather than a regression introduced
    /// here.
    /// </summary>
    public Result<object?> Validate(object? scalar, CustomField definition)
    {
        var input = scalar as DateTimeZoneInput ?? new DateTimeZoneInput(null, null);

        if (!TryToDateTime(input.Value, out var instant))
        {
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                _l["customFields.values.dateTimeExpected", new { key = definition.Key }]
            );
        }

        var zoneResult = TimeZoneContext.Create(input.TimeZoneId);
        if (zoneResult.IsFailure)
        {
            return zoneResult.Error;
        }

        return (object?)
            new DateTimeZoneValue(
                DateTime.SpecifyKind(instant, DateTimeKind.Utc),
                zoneResult.Value.TimeZoneId
            );
    }

    /// <summary>
    /// Writes both ValueDate (the UTC instant) and ValueTimeZoneId together,
    /// always as one unit -- Validate never returns a DateTimeZoneValue with
    /// one populated and the other missing, so these two columns can never
    /// drift apart for a row this handler writes. Nulls every other column,
    /// including ValueDateOnly (Date's column) and ValueLongText, same
    /// "exactly one Value* column-PAIR populated per row" invariant
    /// LongText/Date make explicit for their own single column.
    /// </summary>
    public void Write(object? validatedScalar, ValueColumnWriter columns)
    {
        var value = validatedScalar as DateTimeZoneValue;
        columns.SetValueText(null);
        columns.SetValueNumber(null);
        columns.SetValueBoolean(null);
        columns.SetValueDate(value?.Value);
        columns.SetValueDateOnly(null);
        columns.SetValueTimeZoneId(value?.TimeZoneId);
        columns.SetValueLongText(null);
    }

    /// <summary>
    /// Unlike DateValueTypeHandler.Project, there is no transition-window
    /// fallback to consider: DateTime is a brand-new enum member with no
    /// pre-existing rows, so every row this handler is ever asked to project
    /// was itself written by this handler's own Write, which always sets
    /// ValueDate and ValueTimeZoneId together. Returns both columns verbatim
    /// as one <see cref="DateTimeZoneValue"/> rather than synthesizing or
    /// hiding anything -- if the two columns were ever found out of sync
    /// (only reachable via a data-integrity bug elsewhere, not any code path
    /// in this handler), the caller sees that mismatch honestly instead of
    /// this method silently papering over it.
    /// </summary>
    public object? Project(ValueColumnReader columns) =>
        columns.ValueDate is { } instant
            ? new DateTimeZoneValue(instant, columns.ValueTimeZoneId)
            : null;

    private static bool TryToDateTime(object? scalar, out DateTime value)
    {
        switch (scalar)
        {
            case DateTime dt:
                value = dt;
                return true;
            case string s
                when DateTime.TryParse(
                    s,
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal,
                    out var parsed
                ):
                value = parsed;
                return true;
            default:
                value = default;
                return false;
        }
    }
}

/// <summary>
/// Wave 3.1 Task 7 (ruling R7). The parsed-but-not-yet-validated payload for
/// a DateTime value: the raw instant scalar (whatever shape
/// <see cref="ValueTypeParsing.ExtractScalar"/> would hand back for a bare
/// scalar -- string/decimal/bool/DateTime/null) paired with the raw IANA
/// zone id string exactly as submitted. Neither piece is validated until
/// <see cref="DateTimeValueTypeHandler.Validate"/> runs.
/// </summary>
public sealed record DateTimeZoneInput(object? Value, string? TimeZoneId);

/// <summary>
/// The validated (instant, zone id) pair persisted by
/// <see cref="DateTimeValueTypeHandler.Write"/> and reassembled by
/// <see cref="DateTimeValueTypeHandler.Project"/>. Value is always
/// <see cref="DateTimeKind.Utc"/> once it comes out of Validate. TimeZoneId
/// is typed nullable only because Project reuses this same shape to hand
/// back whatever the two columns actually contain -- for any row this
/// handler itself ever wrote, both are always populated together (see
/// Write's own doc comment); Validate itself never returns this type with
/// one piece set and the other missing.
/// </summary>
public sealed record DateTimeZoneValue(DateTime Value, string? TimeZoneId);
