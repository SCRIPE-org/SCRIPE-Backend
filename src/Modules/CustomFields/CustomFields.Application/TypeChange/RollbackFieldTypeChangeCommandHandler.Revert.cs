using CustomFields.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace CustomFields.Application.TypeChange;

/// <summary>
/// Represents the RollbackFieldTypeChangeCommandHandler type.
/// </summary>
public sealed partial class RollbackFieldTypeChangeCommandHandler
{
    /// <summary>
    /// Moves the field's declared type back to what it was recorded as being before the forward
    /// change.
    ///
    /// <para>
    /// Refuses when the run's snapshots name more than one field definition. One run changes one
    /// field, so several definitions in one run means the store is corrupt, and guessing which field to
    /// revert would be worse than leaving the type alone and saying so.
    /// </para>
    /// </summary>
    private async Task<bool> RevertTypeAsync(
        IReadOnlyList<Domain.Entities.FieldValueSnapshot> snapshots,
        CancellationToken ct
    )
    {
        var definitionIds = snapshots.Select(s => s.FieldDefinitionId).Distinct().ToList();
        if (definitionIds.Count != 1)
        {
            _logger.LogError(
                "Run covers {Count} field definitions; expected exactly one. The declared type was "
                    + "not reverted.",
                definitionIds.Count
            );
            return false;
        }

        var fieldId = definitionIds[0];

        // NOT the FieldVersionId route: every snapshot's prior FieldVersionId points at the version
        // that was current before the change, but the change command updates that same version row
        // in place, so re-reading it now would show the NEW type, not the old one. The version is not
        // a usable source of truth here because it was never left untouched.
        var priors = snapshots
            .Select(s => FieldValuePriorState.Deserialize(s.PriorStateJson))
            .Where(p => p is not null)
            .Select(p => p!)
            .ToList();

        // Primary source: the declared type FieldValuePriorState.Capture recorded at the instant
        // before the forward change touched anything. This is exact -- it distinguishes Percent,
        // Rating and Number even though all three share ValueNumber, because it was read from the
        // field itself rather than guessed from a column afterward.
        var declared = priors.Select(p => p.PriorValueType).FirstOrDefault(t => t is not null);

        // Fallback for a snapshot captured before PriorValueType existed: infer the column family the
        // stored value populated. Ambiguous by nature (Number/Percent/Rating all share ValueNumber),
        // but it is what every snapshot could offer before this property existed, and a legacy
        // snapshot must still roll back rather than hard-fail.
        var resolved = declared ?? InferFromColumnFamily(priors);

        if (resolved is null)
        {
            _logger.LogWarning(
                "Neither a recorded prior type nor a populated value column could establish what this "
                    + "field's type was before the change. Values were restored; the declared type was not "
                    + "reverted."
            );
            return false;
        }

        var field = await _fields.GetByIdAsync(fieldId, ct);
        if (field is null)
        {
            return false;
        }

        field.ValueType = resolved.Value;
        _fields.Update(field);

        var twins = await _definitions.FindAsync(
            d => d.EntityTypeKey == field.EntityTypeKey && d.StableKey == field.Key,
            ct
        );
        var twin = twins.FirstOrDefault();
        if (twin is not null)
        {
            var published = (await _versions.GetByDefinitionIdsAsync([twin.Id], ct))
                .Where(v => v.Status == FieldVersionStatus.Published)
                .OrderByDescending(v => v.VersionNumber)
                .FirstOrDefault();

            if (published is not null)
            {
                published.ValueType = resolved.Value;
                _versions.Update(published);
            }
        }

        return true;
    }

    /// <summary>
    /// The fallback path for a snapshot with no recorded <see cref="FieldValuePriorState.PriorValueType"/>
    /// -- one written before that property existed. Tries every prior state in the run and uses the
    /// first that infers to something.
    /// </summary>
    private static CustomFieldValueType? InferFromColumnFamily(
        IEnumerable<FieldValuePriorState> priors
    ) => priors.Select(InferType).FirstOrDefault(t => t is not null);

    /// <summary>
    /// Which value type a captured prior state must have belonged to, from the column it populated.
    /// Only ever consulted as a fallback now -- see <see cref="InferFromColumnFamily"/> -- for a
    /// snapshot that predates <see cref="FieldValuePriorState.PriorValueType"/>.
    ///
    /// <para>
    /// Ambiguous by nature and honest about it. <c>ValueNumber</c> is shared by Number, Percent and
    /// Rating, and <c>ValueText</c> by Text and several format-validated types, so this cannot recover
    /// the exact member in those families — it recovers the column family. Returns null for an empty
    /// prior state, because a row that held nothing carries no evidence of its own type.
    /// </para>
    ///
    /// <para>
    /// The consequence is the one this file used to accept unconditionally and now only falls back to:
    /// for a legacy snapshot with no recorded <c>PriorValueType</c>, a Percent-to-Number rollback would
    /// still restore the declared type as Number rather than Percent. An operator would have to set
    /// that back by hand. Every snapshot captured going forward carries the exact answer instead.
    /// </para>
    /// </summary>
    private static CustomFieldValueType? InferType(FieldValuePriorState prior)
    {
        if (prior.ValueLongText is not null)
            return CustomFieldValueType.LongText;
        if (prior.ValueDateOnly is not null)
            return CustomFieldValueType.Date;
        if (prior.ValueDate is not null)
            return CustomFieldValueType.DateTime;
        if (prior.ValueBoolean is not null)
            return CustomFieldValueType.Boolean;
        if (prior.SelectedOptionIds.Count > 0)
            return CustomFieldValueType.MultiSelect;
        if (prior.ValueOptionId is not null)
            return CustomFieldValueType.Select;
        if (prior.ValueCurrencyCode is not null)
            return CustomFieldValueType.Currency;
        if (prior.ValueNumber is not null)
            return CustomFieldValueType.Number;
        if (prior.ValueText is not null)
            return CustomFieldValueType.Text;
        return null;
    }
}
