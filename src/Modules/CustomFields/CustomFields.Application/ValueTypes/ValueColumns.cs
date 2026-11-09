using CustomFields.Domain.Entities;

namespace CustomFields.Application.ValueTypes;

/// <summary>
/// Write-side accessor bundle for the full column-set CustomFieldValue and
/// EntityFieldValue expose for one stored value -- exactly one populated per
/// row (D25). Widened by Wave 3.1 Task 2 (ruling R9) from
/// IValueTypeHandler.Write's original 4 positional Action parameters (Wave 2
/// Step 2.1) to this one bundled shape, because this wave alone adds 3 more
/// columns (ValueDateOnly, ValueTimeZoneId, ValueLongText) and at least 3
/// later waves each add another (Wave 3.2's Phone region code and Currency
/// currency code, Wave 3.4's File/Image media reference, Wave 4's
/// EntityReference target pair) -- a positional 4/5/6/7-argument signature
/// would break every one of Write's call sites again each time a column is
/// added. A bundled, positionally-constructed record absorbs a new column as
/// a new property on this type; IValueTypeHandler.Write's own signature does
/// not change again.
///
/// Every property is a required positional constructor parameter (not an
/// optional/init one with a default), so a call site that omits a column
/// fails to COMPILE instead of silently leaving that column unhandled -- R9's
/// own "distinguishable at compile time or fail loudly, never silently drop
/// a column" requirement.
///
/// The three new-in-Wave-3.1 accessors (SetValueDateOnly, SetValueTimeZoneId,
/// SetValueLongText) were genuine no-ops through Task 2; Task 3 gave
/// CustomFieldValue/EntityFieldValue the backing columns and wired
/// ValueColumnMapping's four methods below to read/write them for real. None
/// of the five pre-3.1 handlers call them yet, matching R9's own words at the
/// time: "the three unused ones simply go unwritten by the five existing
/// handlers" -- still true until T5/T6/T7 (LongText/Date/DateTime) ship.
///
/// Wave 3.3 Backend Task A (ruling R2) adds the 8th accessor,
/// SetValueCurrencyCode -- exactly the "Currency currency code" addition
/// this doc comment forecast above. Same "required positional parameter,
/// fails to compile if forgotten" contract as every prior column; every
/// pre-existing test file constructing this record directly (the entire
/// tests/CustomFields.Application.Tests/ValueTypes folder) needed a
/// mechanical 8th-argument update for this reason, same as Task 2's own
/// original widening did. Only CurrencyValueTypeHandler calls the new setter
/// for real; every other handler leaves it unwritten, the same accepted gap
/// this comment already documents above for
/// ValueDateOnly/ValueTimeZoneId/ValueLongText's own pre-3.1 handlers -- see
/// each of those Write tests' own "currencyCode stays sentinel/unchanged"
/// assertion for the concrete, pinned proof of this.
///
/// Wave 4 adds the 9th and 10th accessors, SetValueTargetEntityTypeKey and
/// SetValueTargetEntityId -- exactly the "Wave 4's EntityReference target
/// pair" this doc comment forecast at the top, arriving as forecast: one new
/// property each on this record, and no change at all to
/// IValueTypeHandler.Write's signature. Same "required positional parameter,
/// fails to compile if forgotten" contract as every prior column, and the
/// same mechanical argument-count update to every test file that constructs
/// this record directly.
///
/// Only EntityReferenceValueTypeHandler and UserReferenceValueTypeHandler
/// call the two new setters. The seventeen handlers that predate the columns
/// leave them unwritten -- the SAME accepted gap this comment already
/// records for ValueCurrencyCode, whose setter is likewise called by only the
/// four handlers written after that column landed (Currency, Color, Duration,
/// Time) and by none of the thirteen written before it. The practical
/// consequence is identical and bounded: a definition whose ValueType is
/// CHANGED from a reference type to, say, Text leaves the target pair
/// populated on the existing row, because Text's Write nulls only the columns
/// that existed when it was written. That residue is invisible on read (Text's
/// Project reads ValueText and nothing else), and repairing it belongs to the
/// type-change conversion path, which owns every other stale-column case of
/// the same shape.
/// </summary>
public sealed record ValueColumnWriter(
    Action<string?> SetValueText,
    Action<decimal?> SetValueNumber,
    Action<bool?> SetValueBoolean,
    Action<DateTime?> SetValueDate,
    Action<DateOnly?> SetValueDateOnly,
    Action<string?> SetValueTimeZoneId,
    Action<string?> SetValueLongText,
    Action<string?> SetValueCurrencyCode,
    Action<string?> SetValueTargetEntityTypeKey,
    Action<Guid?> SetValueTargetEntityId
);

/// <summary>
/// Read-side companion to <see cref="ValueColumnWriter"/>: the full
/// column-set CustomFieldValue and EntityFieldValue expose for one stored
/// value, passed by value rather than by accessor (nothing to mutate on a
/// read). Same widening reasoning, and the same "one column, one property,
/// no signature change" extensibility contract, as ValueColumnWriter -- see
/// its own doc comment. Widened from IValueTypeHandler.Project's original 4
/// positional nullable parameters (Wave 2 Step 2.1). Wave 3.3 Backend Task A
/// adds ValueCurrencyCode as the 8th property, mirroring ValueColumnWriter's
/// own addition above. Wave 4 adds ValueTargetEntityTypeKey and
/// ValueTargetEntityId as the 9th and 10th, mirroring ValueColumnWriter's own
/// pair. Note that ValueTargetEntityTypeKey is the REFERENCED record's entity
/// type, never the owner record's -- the owner's EntityTypeKey is not part of
/// this bundle at all, since no handler has ever needed it.
/// </summary>
public sealed record ValueColumnReader(
    string? ValueText,
    decimal? ValueNumber,
    bool? ValueBoolean,
    DateTime? ValueDate,
    DateOnly? ValueDateOnly,
    string? ValueTimeZoneId,
    string? ValueLongText,
    string? ValueCurrencyCode,
    string? ValueTargetEntityTypeKey,
    Guid? ValueTargetEntityId
);

/// <summary>
/// Maps CustomFieldValue's and EntityFieldValue's own typed columns onto
/// <see cref="ValueColumnWriter"/>/<see cref="ValueColumnReader"/> --
/// centralised here, once per entity per direction, rather than re-derived
/// at each of the module's Write/Project call sites (currently 2 Write call
/// sites in SaveEntityCustomFieldValuesCommandHandler and 4 Project call
/// sites across GetEntityCustomFieldValuesQueryHandler and
/// GetBulkEntityCustomFieldValuesQueryHandler). Wave 3.1 Task 3 added
/// ValueDateOnly/ValueTimeZoneId/ValueLongText to both entities; these four
/// methods were the ONLY places that needed to change to start actually
/// reading and writing them -- every Write/Project call site stayed untouched.
/// Wave 3.3 Backend Task A (ruling R2) adds ValueCurrencyCode to both
/// entities the same way -- both tables, not just EntityFieldValue, per R2's
/// own reasoning: the read cutover is off in every environment, so
/// CustomFieldValue remains the live read source everywhere. Wave 4 adds the
/// ValueTargetEntityTypeKey/ValueTargetEntityId pair to both entities the same
/// way and for the same reason, and again these four methods were the only
/// places that had to change to start reading and writing them.
/// </summary>
public static class ValueColumnMapping
{
    public static ValueColumnWriter ToWriter(this CustomFieldValue row) =>
        new(
            SetValueText: v => row.ValueText = v,
            SetValueNumber: v => row.ValueNumber = v,
            SetValueBoolean: v => row.ValueBoolean = v,
            SetValueDate: v => row.ValueDate = v,
            // Wave 3.1 Task 3 wires these three: the columns now exist on CustomFieldValue.
            SetValueDateOnly: v => row.ValueDateOnly = v,
            SetValueTimeZoneId: v => row.ValueTimeZoneId = v,
            SetValueLongText: v => row.ValueLongText = v,
            // Wave 3.3 Backend Task A (ruling R2): the column now exists on CustomFieldValue.
            SetValueCurrencyCode: v => row.ValueCurrencyCode = v,
            // Wave 4: the columns now exist on CustomFieldValue.
            SetValueTargetEntityTypeKey: v => row.ValueTargetEntityTypeKey = v,
            SetValueTargetEntityId: v => row.ValueTargetEntityId = v
        );

    public static ValueColumnWriter ToWriter(this EntityFieldValue value) =>
        new(
            SetValueText: v => value.ValueText = v,
            SetValueNumber: v => value.ValueNumber = v,
            SetValueBoolean: v => value.ValueBoolean = v,
            SetValueDate: v => value.ValueDate = v,
            // Wave 3.1 Task 3 wires these three: the columns now exist on EntityFieldValue.
            SetValueDateOnly: v => value.ValueDateOnly = v,
            SetValueTimeZoneId: v => value.ValueTimeZoneId = v,
            SetValueLongText: v => value.ValueLongText = v,
            // Wave 3.3 Backend Task A (ruling R2): the column now exists on EntityFieldValue.
            SetValueCurrencyCode: v => value.ValueCurrencyCode = v,
            // Wave 4: the columns now exist on EntityFieldValue.
            SetValueTargetEntityTypeKey: v => value.ValueTargetEntityTypeKey = v,
            SetValueTargetEntityId: v => value.ValueTargetEntityId = v
        );

    public static ValueColumnReader ToReader(this CustomFieldValue value) =>
        new(
            ValueText: value.ValueText,
            ValueNumber: value.ValueNumber,
            ValueBoolean: value.ValueBoolean,
            ValueDate: value.ValueDate,
            // Wave 3.1 Task 3 wires these three: the columns now exist on CustomFieldValue.
            ValueDateOnly: value.ValueDateOnly,
            ValueTimeZoneId: value.ValueTimeZoneId,
            ValueLongText: value.ValueLongText,
            // Wave 3.3 Backend Task A (ruling R2): the column now exists on CustomFieldValue.
            ValueCurrencyCode: value.ValueCurrencyCode,
            // Wave 4: the columns now exist on both entities.
            ValueTargetEntityTypeKey: value.ValueTargetEntityTypeKey,
            ValueTargetEntityId: value.ValueTargetEntityId
        );

    public static ValueColumnReader ToReader(this EntityFieldValue value) =>
        new(
            ValueText: value.ValueText,
            ValueNumber: value.ValueNumber,
            ValueBoolean: value.ValueBoolean,
            ValueDate: value.ValueDate,
            // Wave 3.1 Task 3 wires these three: the columns now exist on EntityFieldValue.
            ValueDateOnly: value.ValueDateOnly,
            ValueTimeZoneId: value.ValueTimeZoneId,
            ValueLongText: value.ValueLongText,
            // Wave 3.3 Backend Task A (ruling R2): the column now exists on EntityFieldValue.
            ValueCurrencyCode: value.ValueCurrencyCode,
            // Wave 4: the columns now exist on both entities.
            ValueTargetEntityTypeKey: value.ValueTargetEntityTypeKey,
            ValueTargetEntityId: value.ValueTargetEntityId
        );
}
