using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using CustomFields.Domain.Interfaces;

namespace CustomFields.Application.VisibilityRules;

/// <summary>
/// The <see cref="IFieldVisibilityRuleLoader"/> implementation — Wave 5 row 5.3. See the interface for
/// why this translation is shared rather than repeated in each handler.
/// </summary>
public sealed class FieldVisibilityRuleLoader : IFieldVisibilityRuleLoader
{
    private static readonly IReadOnlyList<FieldVisibilityRuleInput> None = [];

    private readonly IFieldVersionRepository _fieldVersions;
    private readonly IFieldVisibilityRuleRepository _rules;

    public FieldVisibilityRuleLoader(
        IFieldVersionRepository fieldVersions,
        IFieldVisibilityRuleRepository rules
    )
    {
        _fieldVersions = fieldVersions;
        _rules = rules;
    }

    public async Task<IReadOnlyList<FieldVisibilityRuleInput>> LoadAsync(
        IReadOnlyList<CustomField> definitions,
        IReadOnlyDictionary<Guid, FieldVersion>? versionsByDefinitionId,
        CancellationToken ct = default
    )
    {
        if (definitions is null || definitions.Count == 0)
        {
            return None;
        }

        var versions =
            versionsByDefinitionId ?? await ResolvePublishedVersionsAsync(definitions, ct);
        if (versions.Count == 0)
        {
            // No Published FieldVersion twin means no rules can exist: ruling R2a refuses rule creation
            // for a twin-less field precisely so that this is a provable statement rather than a
            // silent fail-open into "everything visible".
            return None;
        }

        var versionIds = versions.Values.Select(v => v.Id).ToList();
        var rules = await _rules.GetByVersionIdsAsync(versionIds, ct);
        if (rules.Count == 0)
        {
            return None;
        }

        // A rule is stored against a FieldVersion; everything downstream speaks CustomField.Key. This
        // is the ONLY place that translation happens.
        var definitionsById = definitions.ToDictionary(d => d.Id);
        var keyByVersionId = new Dictionary<Guid, string>();
        foreach (var (definitionId, version) in versions)
        {
            if (definitionsById.TryGetValue(definitionId, out var owner))
            {
                keyByVersionId[version.Id] = owner.Key;
            }
        }

        var inputs = new List<FieldVisibilityRuleInput>(rules.Count);
        foreach (var rule in rules)
        {
            // A rule whose version does not map back to one of these definitions has no resolvable
            // target. Unreachable via the id set above, but a rule with no target must never be
            // allowed to hide an unrelated field, so it is dropped rather than guessed at.
            if (!keyByVersionId.TryGetValue(rule.FieldVersionId, out var targetKey))
            {
                continue;
            }

            inputs.Add(
                new FieldVisibilityRuleInput(
                    targetKey,
                    rule.ExpressionJson,
                    rule.Priority,
                    rule.Id,
                    rule.RuleType
                )
            );
        }

        return inputs.Count == 0 ? None : inputs;
    }

    /// <summary>
    /// Definition id → its currently Published version, highest <c>VersionNumber</c> wins.
    ///
    /// "Currently Published" is a deliberate ruling (R2d), not the only defensible reading. The sibling
    /// <c>ReconcileEntityFieldValuesQueryHandler</c> documents the opposite rule for interpreting a
    /// stored value — use the version stamped on the row, not whichever is Published now. That is right
    /// for its purpose and wrong for this one: rules are CONFIGURATION, so editing a rule must affect
    /// existing records, whereas pinning evaluation to the version a value happened to be written under
    /// would make rule edits invisible.
    ///
    /// Grouped rather than a bare ToDictionary because the unique index is
    /// <c>(FieldDefinitionId, VersionNumber)</c>, not <c>(FieldDefinitionId)</c> — the schema permits
    /// several versions per definition even though only one is minted today.
    /// </summary>
    private async Task<IReadOnlyDictionary<Guid, FieldVersion>> ResolvePublishedVersionsAsync(
        IReadOnlyList<CustomField> definitions,
        CancellationToken ct
    )
    {
        var definitionIds = definitions.Select(d => d.Id).ToList();
        return (await _fieldVersions.GetByDefinitionIdsAsync(definitionIds, ct))
            .Where(v => v.Status == FieldVersionStatus.Published)
            .GroupBy(v => v.FieldDefinitionId)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(v => v.VersionNumber).First());
    }
}
