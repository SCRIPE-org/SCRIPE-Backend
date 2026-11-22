using CustomFields.Domain.Entities;

namespace CustomFields.Application.VisibilityRules;

/// <summary>
/// Loads the <c>Context</c> visibility rules applying to a set of custom-field definitions, already
/// translated into the evaluator's own shape — Wave 5 row 5.3.
///
/// WHY THIS IS A SHARED SERVICE AND NOT INLINE IN EACH HANDLER
/// ---------------------------------------------------------
/// Three call sites need it: the save handler and both read handlers. The translation it performs is
/// not trivial — a rule is stored against a <c>FieldVersion</c> while the evaluator, the value payload
/// and Tier 1's restrictions all speak <c>CustomField.Key</c>, and the bridge between them is a reused
/// primary key (<c>FieldDefinition.Id == CustomField.Id</c>, ruling D2) rather than a foreign key.
/// Three hand-written copies of that mapping is precisely the drift this module has been bitten by
/// repeatedly, so it lives in one place.
/// </summary>
public interface IFieldVisibilityRuleLoader
{
    /// <summary>
    /// Every rule governing any of <paramref name="definitions"/>, keyed to its target field's
    /// <c>Key</c>. Empty when nothing applies, which is the overwhelmingly common case.
    /// </summary>
    /// <param name="definitions">
    /// The definitions in play. On a read path this is the restriction-FILTERED set, deliberately: a
    /// rule whose operand the caller may not read is refused at configuration time (ruling R7), so a
    /// filtered set cannot change any rule's outcome — and evaluating over the unfiltered set instead
    /// would let the presence of a dependent field disclose a restricted operand's value.
    /// </param>
    /// <param name="versionsByDefinitionId">
    /// A pre-resolved definition-id → Published <c>FieldVersion</c> map when the caller already has
    /// one, or null to have it resolved here. The save handler already bulk-loads exactly this map
    /// before its own loop, so passing it avoids a second identical query; the read handlers have no
    /// such map and pass null.
    /// </param>
    Task<IReadOnlyList<FieldVisibilityRuleInput>> LoadAsync(
        IReadOnlyList<CustomField> definitions,
        IReadOnlyDictionary<Guid, FieldVersion>? versionsByDefinitionId,
        CancellationToken ct = default
    );
}
