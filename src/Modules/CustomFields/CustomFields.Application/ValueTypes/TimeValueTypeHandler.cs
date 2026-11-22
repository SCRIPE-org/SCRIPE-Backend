using System.Globalization;
using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;

namespace CustomFields.Application.ValueTypes;

/// <summary>
/// Wave 3.3 Backend Task B (pre-plan analysis ruling R3). Time is a plain
/// <c>ValueText</c> scalar, structured after <see cref="PhoneValueTypeHandler"/>'s
/// precedent -- structural grammar validated by a hand-rolled, bounded parse,
/// never a regex (trap #6; CWE-1333), kept consistent with this module's own
/// established default for a CODE-owned structural check this simple, the
/// same choice Phone/Email already made for their own grammars.
///
/// STORAGE (R3): canonical zero-padded <c>HH:mm:ss</c> text in
/// <c>ValueText</c>. Explicitly NOT <c>TimeOnly</c> -- <c>TimeOnly</c> is
/// already shipped in
/// <c>Venue.Domain.Entities.OperatingPolicy.OpensAt</c>/
/// <c>ClosesAt</c> and already maps to <c>NVARCHAR2(48)</c> -- a LEXICAL
/// STRING -- on Oracle (confirmed real DDL,
/// Oracle/20260727190110_AddFacilityOperationsEntities.cs:83-84), because
/// <c>DatabaseConventions.cs</c> has branches for bool/Guid/DateTime/DateOnly
/// but none for <c>TimeOnly</c>. Adding one would require a new
/// <c>ApplyTimeOnlyConversion</c> in a Core file outside this module, AND
/// would be a non-additive change against that already-shipped, LIVE Oracle
/// table -- worse than the drift Wave 3.1 accepted for
/// <c>ApiKeyDailyStats</c>, and does not belong in a "zero new DDL" batch.
/// Oracle stores <c>TimeOnly</c> as a string anyway, so text loses nothing on
/// that provider; zero-padded <c>HH:mm:ss</c> also sorts correctly
/// lexically, so ordering is preserved on every provider. (The pre-existing
/// Oracle <c>TimeOnly</c> defect on <c>OperatingPolicy</c> is a real,
/// separate FacilityOperations-owned gap -- surfaced here per R3, not
/// adopted or fixed by this task.)
///
/// PADDING/CANONICALISATION (R3's own open decision, resolved here): a
/// single-digit hour/minute/second component (e.g. <c>"9:5:0"</c>) IS
/// ACCEPTED and NORMALISED to the zero-padded canonical form
/// (<c>"09:05:00"</c>) before it is stored -- not rejected. There is no
/// ambiguity to lose in accepting it (a client submitting "9:5:0"
/// unambiguously means 09:05:00), and accept-then-normalise is this same
/// wave's own established pattern for a value with more than one
/// textually-legal surface form -- see <see cref="ColorValueTypeHandler"/>'s
/// own case-canonicalisation decision, made the same wave for the identical
/// reason. This makes "cannot persist two ways" true STRUCTURALLY: only the
/// canonical zero-padded shape is ever the STORED value regardless of how
/// many digits the client submitted, so two clients submitting <c>"9:05:00"</c>
/// and <c>"09:05:00"</c> always converge on the identical stored string.
///
/// GRAMMAR: three ':'-separated components, each 1-2 ASCII digits (no sign,
/// no whitespace, no 3+-digit component); 24-hour, real range checks --
/// hours 0-23, minutes 0-59, seconds 0-59 (R3). Surrounding whitespace on the
/// whole submitted string is trimmed first, same as Phone/Email's own
/// Validate. Both failure modes (wrong shape entirely, and right shape but an
/// out-of-range component) report the SAME message -- the same "one message
/// for one underlying constraint" choice Rating's own doc comment makes for
/// its non-integer/out-of-range cases: from outside, both are simply "not a
/// valid time".
/// </summary>
public sealed class TimeValueTypeHandler : IValueTypeHandler
{
    private readonly ILocalizer _l;

    public TimeValueTypeHandler(ILocalizer localizer) => _l = localizer;

    public CustomFieldValueType Type => CustomFieldValueType.Time;

    /// <summary>
    /// FieldConfigType "time" -- a REAL, already-declared member of
    /// SCRIPE-Frontend's generic-form.tsx FieldConfig["type"] union (R6), not
    /// an invented one. R6's own finding is that this member is currently
    /// MIS-ROUTED, not MISSING: GenericForm sends "time" through DatePicker
    /// via an <c>as any</c> cast, but DatePicker's own <c>type</c> prop is
    /// only <c>"date" | "datetime-local"</c>, with no "time" branch anywhere
    /// in its logic -- an untested, effectively-undefined rendering path
    /// today. Declaring anything OTHER than "time" here (e.g. falling back to
    /// "text") would repeat the exact mistake LongText's own Task 5 doc
    /// comment warns against: shipping a Descriptor that dodges a real gap by
    /// being dishonest about what this value actually IS. That rendering gap
    /// is real and is explicitly left to this wave's own Frontend batch
    /// (pre-plan §3 batching: "a real time control per R6") to close --
    /// either giving DatePicker a genuine "time" branch or exporting the
    /// existing, currently un-exported <c>&lt;input type="time"&gt;</c>
    /// embedded in custom-calendar.tsx:948-953 -- the same "declare the real
    /// concept honestly, defer the concrete UI to Frontend" precedent
    /// Currency's own Task A Descriptor doc comment already set for its
    /// currency-code companion input.
    ///
    /// HasPlaceholder: false -- matching Date/DateTime's own precedent:
    /// native temporal HTML controls (date, datetime-local, and by the same
    /// reasoning, time) carry no meaningful placeholder concept in this
    /// codebase's convention (see DateTimeValueTypeHandler's own doc comment,
    /// which verifies this directly against generic-form.tsx for
    /// "datetime"). BadgeVariant "warning" reused from Date/DateTime -- same
    /// temporal-value family; badge variants are not required to be unique.
    /// </summary>
    public ValueTypeDescriptor Descriptor =>
        new(
            LabelKey: "customField.valueTypes.time",
            BadgeVariant: "warning",
            HasPlaceholder: false,
            HasOptions: false,
            FieldConfigType: "time"
        );

    public (object?, bool) Parse(object? raw) => ValueTypeParsing.ExtractScalar(raw);

    public bool IsEmpty(object? scalar) =>
        scalar is null || (scalar is string s && string.IsNullOrWhiteSpace(s));

    /// <summary>
    /// Trims surrounding whitespace, then checks/normalises the <c>HH:mm:ss</c>
    /// grammar via <see cref="TryParseCanonical"/> -- see this class's own
    /// doc comment for the accept-and-normalise padding decision and the
    /// hand-rolled-not-regex choice.
    /// </summary>
    public Result<object?> Validate(object? scalar, CustomField definition)
    {
        var text = scalar?.ToString();
        var trimmed = text?.Trim() ?? string.Empty;

        if (!TryParseCanonical(trimmed, out var canonical))
        {
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                _l["customFields.values.timeInvalid", new { key = definition.Key }]
            );
        }

        return canonical;
    }

    /// <summary>
    /// Hand-rolled, bounded parse -- deliberately NOT a regex, matching
    /// Phone/Email's own precedent for a code-owned structural check (this
    /// class's own doc comment). Splits on ':', requires exactly 3
    /// components, each 1-2 ASCII digits, then range-checks
    /// hours/minutes/seconds and re-formats zero-padded. Never throws for any
    /// input, including an empty/whitespace-only string (fails the
    /// 3-component check immediately).
    /// </summary>
    private static bool TryParseCanonical(string candidate, out string canonical)
    {
        canonical = string.Empty;

        var parts = candidate.Split(':');
        if (parts.Length != 3)
        {
            return false;
        }

        if (!TryParseComponent(parts[0], out var hour) || hour is < 0 or > 23)
        {
            return false;
        }

        if (!TryParseComponent(parts[1], out var minute) || minute is < 0 or > 59)
        {
            return false;
        }

        if (!TryParseComponent(parts[2], out var second) || second is < 0 or > 59)
        {
            return false;
        }

        // Explicit InvariantCulture on each component -- NOT a bare "D2"
        // interpolation -- because some locales (Arabic first among them,
        // and this codebase treats Arabic as first-class) substitute native
        // national digits for ASCII 0-9 under CurrentCulture formatting.
        // HH:mm:ss must stay ASCII digits on every locale for the lexical
        // sort property (R3) to hold.
        canonical = string.Concat(
            hour.ToString("D2", CultureInfo.InvariantCulture),
            ":",
            minute.ToString("D2", CultureInfo.InvariantCulture),
            ":",
            second.ToString("D2", CultureInfo.InvariantCulture)
        );
        return true;
    }

    /// <summary>
    /// One HH/mm/ss component: exactly 1 or 2 ASCII digit characters, nothing
    /// else -- no sign, no whitespace, no 3+-digit run. The length check runs
    /// FIRST and bounds the loop below to at most 2 iterations, so this can
    /// never backtrack or loop unboundedly on adversarial input.
    /// </summary>
    private static bool TryParseComponent(string part, out int value)
    {
        value = 0;

        if (part.Length is 0 or > 2)
        {
            return false;
        }

        foreach (var c in part)
        {
            if (c is not (>= '0' and <= '9'))
            {
                return false;
            }
        }

        value = int.Parse(part, CultureInfo.InvariantCulture);
        return true;
    }

    public void Write(object? validatedScalar, ValueColumnWriter columns)
    {
        columns.SetValueText(validatedScalar as string);
        columns.SetValueNumber(null);
        columns.SetValueBoolean(null);
        columns.SetValueDate(null);
        columns.SetValueDateOnly(null);
        columns.SetValueTimeZoneId(null);
        columns.SetValueLongText(null);
        columns.SetValueCurrencyCode(null);
    }

    public object? Project(ValueColumnReader columns) => columns.ValueText;
}
