using System.Text.Json;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;

namespace CustomFields.Application.TypeChange;

/// <summary>
/// The serialized prior state of one <see cref="EntityFieldValue"/> — what
/// <see cref="FieldValueSnapshot.PriorStateJson"/> holds.
///
/// <para>
/// A flat record with one property per value column, plus the child option ids and the field's own
/// declared type at capture time. Deliberately NOT the entity itself: serializing an EF entity would
/// drag navigation properties, the concurrency stamp and audit columns into the payload, and a later
/// change to the entity's shape would silently change what an older snapshot deserializes into.
/// </para>
///
/// <para>
/// <b>Every property is nullable and none is required.</b> An older snapshot written before a new
/// column existed must still deserialize — it simply carries null for the column it never knew about,
/// which is exactly right, because that column held nothing at capture time either.
/// </para>
/// </summary>
public sealed record FieldValuePriorState
{
    public Guid FieldVersionId { get; init; }

    /// <summary>
    /// The field's own declared <c>ValueType</c> at the instant BEFORE the forward change touched
    /// anything — what a rollback needs to restore, as distinct from what column the value happens
    /// to sit in afterward.
    ///
    /// <para>
    /// <b>Why this exists at all:</b> several members share a storage column — Number, Percent and
    /// Rating all live in <c>ValueNumber</c> — so which column a restored value populates can prove
    /// the column FAMILY but never the exact member. Recording the declared type at capture time,
    /// while it is still the pre-change value and cannot yet have been overwritten, is the only way
    /// to answer "what was it" rather than "what could it have been" on rollback.
    /// </para>
    ///
    /// <para>
    /// Nullable like every other property here, and for the same reason: a snapshot captured by a
    /// build that predates this property deserializes with this null, not with a default enum
    /// member standing in for "unknown". <see cref="RollbackFieldTypeChangeCommand"/> treats null as
    /// "fall back to inferring the column family", never as a hard failure.
    /// </para>
    /// </summary>
    public CustomFieldValueType? PriorValueType { get; init; }

    /// <summary>
    /// The field's target <c>ValueType</c> that the conversion run transitioned TO, used by
    /// rollback to verify that a newer conversion has not already superseded this run.
    /// </summary>
    public CustomFieldValueType? TargetValueType { get; init; }

    public string? ValueText { get; init; }
    public decimal? ValueNumber { get; init; }
    public bool? ValueBoolean { get; init; }
    public DateTime? ValueDate { get; init; }
    public DateOnly? ValueDateOnly { get; init; }
    public string? ValueTimeZoneId { get; init; }
    public string? ValueLongText { get; init; }
    public string? ValueCurrencyCode { get; init; }
    public Guid? ValueOptionId { get; init; }

    /// <summary>
    /// The <c>FieldOption</c> ids selected on a MultiSelect, in stored order.
    ///
    /// <para>
    /// <b>Captured but NOT restored by <see cref="RestoreOnto"/>, and the gap is deliberate rather
    /// than forgotten.</b> An earlier version of this comment claimed these were captured so a rollback
    /// would not lose them, which the code did not do — <see cref="RestoreOnto"/> writes scalar columns
    /// only, and it cannot do otherwise, because child rows live in another table that a pure record
    /// has no way to reach.
    /// </para>
    ///
    /// <para>
    /// That mismatch is currently harmless, because no conversion on
    /// <c>ValueTypeConversion</c>'s allowlist touches the child table — the Select and MultiSelect
    /// conversions were withdrawn for precisely this reason. The capture is retained because it costs
    /// nothing, and because whichever future job restores children will need the data to have been
    /// there all along rather than starting to collect it then. Order is preserved for when that
    /// happens: MultiSelect's stored read-order IS selection order, so restoring it shuffled would
    /// change what the record displays.
    /// </para>
    ///
    /// <para>
    /// Anything that adds a child-touching conversion MUST extend the restore path in the same change.
    /// A capture without a restore is a snapshot that reports success and loses data.
    /// </para>
    /// </summary>
    public IReadOnlyList<Guid> SelectedOptionIds { get; init; } = [];

    /// <summary>
    /// Explicit options, so a round trip is stable regardless of host defaults. Not web defaults:
    /// this payload is never bound from a request, and camel-casing it would only make an older
    /// snapshot unreadable if the convention were ever changed.
    /// </summary>
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = false,
    };

    /// <summary>
    /// Captures the prior state of a value row and its selected options.
    /// </summary>
    /// <param name="value">The row as it stands before the forward conversion touches it.</param>
    /// <param name="selectedOptionIds">The MultiSelect children, captured but not restored — see
    /// <see cref="SelectedOptionIds"/>.</param>
    /// <param name="priorValueType">
    /// The field's declared <c>ValueType</c> at this same instant — the value the caller is about to
    /// convert FROM. Must be read before the field's own ValueType is overwritten, or this captures
    /// the new type instead of the old one and defeats the whole point of the property.
    /// </param>
    public static FieldValuePriorState Capture(
        EntityFieldValue value,
        IReadOnlyList<Guid> selectedOptionIds,
        CustomFieldValueType priorValueType,
        CustomFieldValueType? targetValueType = null
    ) =>
        new()
        {
            FieldVersionId = value.FieldVersionId,
            PriorValueType = priorValueType,
            TargetValueType = targetValueType,
            ValueText = value.ValueText,
            ValueNumber = value.ValueNumber,
            ValueBoolean = value.ValueBoolean,
            ValueDate = value.ValueDate,
            ValueDateOnly = value.ValueDateOnly,
            ValueTimeZoneId = value.ValueTimeZoneId,
            ValueLongText = value.ValueLongText,
            ValueCurrencyCode = value.ValueCurrencyCode,
            ValueOptionId = value.ValueOptionId,
            SelectedOptionIds = selectedOptionIds,
        };

    public string Serialize() => JsonSerializer.Serialize(this, SerializerOptions);

    /// <summary>
    /// Deserializes a snapshot payload, or null when it cannot be read.
    ///
    /// <para>
    /// Returns null rather than throwing, and a caller must treat null as "this row cannot be rolled
    /// back" and report it — not skip it silently. A rollback that quietly ignored an unreadable
    /// snapshot would report success while leaving converted data in place, which is the single worst
    /// outcome available to this feature.
    /// </para>
    /// </summary>
    public static FieldValuePriorState? Deserialize(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<FieldValuePriorState>(json, SerializerOptions);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>
    /// Writes this prior state back onto a value row. Does not touch the row's identity, tenant or
    /// owner — only the value columns and the version stamp it was captured with.
    ///
    /// <para>
    /// <b>Restores scalar columns ONLY.</b> <see cref="SelectedOptionIds"/> is not written back: those
    /// are rows in <c>EntityFieldValueOption</c>, and a pure record cannot reach another table. See
    /// that property for why the asymmetry is currently harmless and what must change alongside it.
    /// </para>
    /// </summary>
    public void RestoreOnto(EntityFieldValue value)
    {
        value.FieldVersionId = FieldVersionId;
        value.ValueText = ValueText;
        value.ValueNumber = ValueNumber;
        value.ValueBoolean = ValueBoolean;
        value.ValueDate = ValueDate;
        value.ValueDateOnly = ValueDateOnly;
        value.ValueTimeZoneId = ValueTimeZoneId;
        value.ValueLongText = ValueLongText;
        value.ValueCurrencyCode = ValueCurrencyCode;
        value.ValueOptionId = ValueOptionId;
    }
}
