using System.Globalization;
using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;

namespace CustomFields.Application.ValueTypes;

/// <summary>
/// Wave 3.1 Task 6 (ruling R6): Date is now a true calendar date, not a UTC
/// timestamp -- it writes <c>ValueDateOnly</c>, not <c>ValueDate</c>.
/// <c>ValueDate</c> is retained UNTOUCHED as DateTime's own column (Task 7)
/// and as the rollback residue for every Date row written before this task
/// shipped; this handler's Write never repopulates it and never clears it on
/// someone else's row (Write always nulls it on ITS OWN writes going
/// forward -- see Write's own doc comment -- but nothing here ever runs an
/// UPDATE against a row this handler isn't the one persisting).
///
/// Validate/Parse are UNCHANGED from Wave 2 Step 2.1 -- ported verbatim from
/// SaveEntityCustomFieldValuesCommandHandler.AssignScalar's Date case and
/// TryToDate. The DateTime.SpecifyKind step is not redundant with TryToDate's
/// AdjustToUniversal/AssumeUniversal parse flags -- those affect how an
/// offset-bearing string parses; SpecifyKind stamps Kind afterward for the
/// (common) case of a date-only string with no offset. Only the STORAGE
/// column (Write) and the READ-side transition fallback (Project) change in
/// this task -- see each method's own doc comment.
/// </summary>
public sealed class DateValueTypeHandler : IValueTypeHandler
{
    private readonly ILocalizer _l;

    public DateValueTypeHandler(ILocalizer localizer) => _l = localizer;

    public CustomFieldValueType Type => CustomFieldValueType.Date;

    /// <summary>Mirrors VALUE_TYPE_CATALOG.Date (valueTypeRegistry.ts) exactly.</summary>
    public ValueTypeDescriptor Descriptor =>
        new(
            LabelKey: "customField.valueTypes.date",
            BadgeVariant: "warning",
            HasPlaceholder: false,
            HasOptions: false,
            FieldConfigType: "date"
        );

    public (object?, bool) Parse(object? raw) => ValueTypeParsing.ExtractScalar(raw);

    public bool IsEmpty(object? scalar) =>
        scalar is null || (scalar is string s && string.IsNullOrWhiteSpace(s));

    public Result<object?> Validate(object? scalar, CustomField definition)
    {
        if (!TryToDate(scalar!, out var date))
        {
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                _l["customFields.values.dateExpected", new { key = definition.Key }]
            );
        }

        return (object?)DateTime.SpecifyKind(date, DateTimeKind.Utc);
    }

    /// <summary>
    /// Wave 3.1 Task 6 (ruling R6): writes <c>ValueDateOnly</c>, not
    /// <c>ValueDate</c> -- <c>ValueDate</c> is DateTime's column now (Task 7)
    /// and is explicitly nulled here on every fresh Date write, same
    /// "exactly one Value* column populated per row" invariant every other
    /// Wave 3.1 handler enforces explicitly (see LongTextValueTypeHandler's
    /// own doc comment on Write). This does NOT touch the rollback residue
    /// left in ValueDate by pre-Task-6 writes of OTHER rows -- Write only
    /// ever runs against the one row it is persisting right now, never a
    /// bulk operation; MoveDateValuesToDateOnlyCommandHandler is the only
    /// code path that touches EXISTING rows' residue, and it never clears
    /// ValueDate either (R6 point 3: "do not clear it").
    ///
    /// Validate's returned scalar is always a UTC-stamped DateTime (see this
    /// class's own doc comment) or null; DateOnly.FromDateTime reads that
    /// value's Year/Month/Day components directly with no timezone
    /// conversion -- see Project's doc comment for why that specific
    /// no-conversion rule is the deliberate one, not an oversight.
    /// </summary>
    public void Write(object? validatedScalar, ValueColumnWriter columns)
    {
        columns.SetValueText(null);
        columns.SetValueNumber(null);
        columns.SetValueBoolean(null);
        columns.SetValueDate(null);
        columns.SetValueDateOnly(validatedScalar is DateTime dt ? DateOnly.FromDateTime(dt) : null);
        columns.SetValueTimeZoneId(null);
        columns.SetValueLongText(null);
    }

    /// <summary>
    /// Wave 3.1 Task 6 (ruling R6, point 5): prefers <c>ValueDateOnly</c>,
    /// falling back to a live-computed calendar date from the
    /// <c>ValueDate</c> residue when <c>ValueDateOnly</c> is still null --
    /// i.e. for any row written before this task shipped and not yet
    /// visited by MoveDateValuesToDateOnlyCommandHandler.
    ///
    /// This is the deliberate answer to the transition-window risk this task
    /// was built to avoid: reading ValueDateOnly alone would make every
    /// pre-existing Date value read back as null -- silent data
    /// disappearance -- from the moment this handler deploys until an
    /// operator runs the data-move command (which may be minutes or days
    /// later, and the command is not run automatically by anything). The
    /// fallback branch computes the SAME value the data-move command will
    /// eventually persist (same DateOnly.FromDateTime rule, see below), so a
    /// value read today and the same value read after the command has run
    /// are byte-identical -- there is no user-visible "the date changed
    /// under me" moment either.
    ///
    /// The fallback always returns a real DateOnly, never the raw DateTime --
    /// deliberately, so the wire shape stays a single consistent JSON date
    /// string regardless of migration state, rather than sometimes an
    /// ISO-8601 date and sometimes an ISO-8601 datetime depending on whether
    /// this one row happens to have been moved yet.
    ///
    /// The conversion rule -- take Year/Month/Day directly off the stored
    /// DateTime with NO timezone conversion (no ToLocalTime/ToUniversalTime)
    /// -- is deliberate, not an oversight: DateValueTypeHandler.Validate
    /// (unchanged since Wave 2) always stamps DateTimeKind.Utc onto the
    /// value before it is written, so the calendar date the ORIGINAL writer
    /// intended is exactly the Y/M/D already sitting in the stored value --
    /// "the calendar day in UTC" is the chosen rule (R6's own text: "the
    /// cast is deterministic on all three providers, but only because the
    /// handler guarantees UTC"). There is no per-value timezone recorded on
    /// a Date value (that is DateTime's ValueTimeZoneId, not Date's), so this
    /// is a real judgment call, not a derivable fact -- recorded here and in
    /// MoveDateValuesToDateOnlyCommandHandler's own doc comment, which
    /// applies the identical rule so the two code paths can never disagree.
    /// </summary>
    public object? Project(ValueColumnReader columns) =>
        columns.ValueDateOnly is { } dateOnly ? dateOnly
        : columns.ValueDate is { } date ? DateOnly.FromDateTime(date)
        : null;

    private static bool TryToDate(object scalar, out DateTime value)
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
