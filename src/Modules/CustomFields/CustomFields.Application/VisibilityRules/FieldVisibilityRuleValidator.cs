using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using CustomFields.Domain.Interfaces;

namespace CustomFields.Application.VisibilityRules;

/// <summary>
/// Every configuration-time guard a <c>Context</c> visibility rule must pass — Wave 5 row 5.3.
///
/// ONE VALIDATOR, NOT TWO COPIES
/// -----------------------------
/// Create and Update both need all of these. Tier 1's ruling R6 had to be implemented twice, on two
/// mutation paths, and its own comment records that a guard present on only one path is bypassable by
/// ordering the edits. Six guards duplicated across two handlers is six chances to drift, so they live
/// here and each handler calls once.
///
/// WHY THESE ARE CONFIGURATION-TIME AND NOT EVALUATION-TIME
/// ------------------------------------------------------
/// Every one of them describes a configuration that cannot be made coherent later. Refusing at save
/// time instead would produce a record nobody can save, or a rule that silently does nothing — both
/// worse than refusing the rule when it is written, when the administrator is present and can fix it.
/// </summary>
public interface IFieldVisibilityRuleValidator
{
    /// <summary>
    /// Validates a proposed rule against every guard. Returns null when it may be saved.
    /// </summary>
    /// <param name="ruleType">The requested type. Only <c>Context</c> is accepted (ruling R1).</param>
    /// <param name="target">The definition the rule governs.</param>
    /// <param name="expressionJson">The raw payload, parsed here so the failure reason is reported once.</param>
    /// <param name="excludeRuleId">
    /// On update, the rule being edited — excluded from the "already a rule" checks so re-saving a rule
    /// does not conflict with itself.
    /// </param>
    Task<Error?> ValidateAsync(
        FieldVisibilityRuleType ruleType,
        CustomField target,
        string? expressionJson,
        Guid? excludeRuleId,
        CancellationToken ct = default
    );
}

/// <inheritdoc />
/// <summary>
/// Represents the FieldVisibilityRuleValidator type.
/// </summary>
public sealed class FieldVisibilityRuleValidator : IFieldVisibilityRuleValidator
{
    /// <summary>
    /// Ruling R17. Deliberately small: rules are evaluated on the hottest read path, once per record
    /// per rule, and there is no quota mechanism anywhere in this module to bound them otherwise. A
    /// field needing more than this many conditions is a field whose model wants rethinking.
    /// </summary>
    public const int MaxRulesPerField = 10;

    private readonly ICustomFieldRepository _definitions;
    private readonly IFieldVisibilityRuleLoader _ruleLoader;
    private readonly IFieldRestrictionQuery _fieldRestrictions;
    private readonly IEntityTypeRegistry _entityTypes;
    private readonly ILocalizer _l;

    public FieldVisibilityRuleValidator(
        ICustomFieldRepository definitions,
        IFieldVisibilityRuleLoader ruleLoader,
        IFieldRestrictionQuery fieldRestrictions,
        IEntityTypeRegistry entityTypes,
        ILocalizer localizer
    )
    {
        _definitions = definitions;
        _ruleLoader = ruleLoader;
        _fieldRestrictions = fieldRestrictions;
        _entityTypes = entityTypes;
        _l = localizer;
    }

    public async Task<Error?> ValidateAsync(
        FieldVisibilityRuleType ruleType,
        CustomField target,
        string? expressionJson,
        Guid? excludeRuleId,
        CancellationToken ct = default
    )
    {
        // â”€â”€ R1: only Context rules exist here â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
        //
        // Permission and Role ask "may THIS CALLER see this field", which is exactly the question
        // Tier 1's field-level security already answers on every surface with mutation-tested guards.
        // Accepting them would stand up a second mechanism for one question, with two places to
        // misconfigure and no defined precedence between them. Refused with a message naming the right
        // tool rather than silently ignored, so an administrator who tries learns where to go.
        if (ruleType != FieldVisibilityRuleType.Context)
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                _l["customFields.visibilityRules.onlyContextSupported"]
            );
        }

        // â”€â”€ The payload must be readable â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
        //
        // Parsed here, once, so the administrator gets the parser's actual reason. A malformed rule
        // that reached storage would HIDE its field (the evaluator's fail-closed policy), which is
        // safe but mystifying — far better to refuse it while someone is looking.
        if (!FieldVisibilityExpression.TryParse(expressionJson, out var expression, out var reason))
        {
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                _l[
                    "customFields.visibilityRules.invalidExpression",
                    new { reason = reason ?? "unknown" }
                ]
            );
        }

        var operandKey = expression!.VisibleWhen.FieldKey;

        // â”€â”€ R8: no self-reference â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
        if (string.Equals(operandKey, target.Key, StringComparison.OrdinalIgnoreCase))
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                _l["customFields.visibilityRules.selfReference", new { key = target.Key }]
            );
        }

        // â”€â”€ R6: a required field cannot be hidden â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
        //
        // The save path demands a value for a required field, and a hidden field is one the client
        // cannot supply — so the record would be permanently unsavable. Identical reasoning to Tier
        // 1's required-versus-restricted guard, and the mirror direction (making a rule target
        // required) is guarded on the definition-update path.
        if (target.IsRequired)
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                _l["customFields.visibilityRules.targetIsRequired", new { key = target.Key }]
            );
        }

        var siblings = await _definitions.GetActiveByEntityTypeAsync(target.EntityTypeKey, ct);

        // â”€â”€ The operand must be a real, active field on the same entity type â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
        //
        // A typo here is not a validation error at evaluation time: an unresolvable operand reads as
        // ABSENT, which never satisfies a comparison, so the target would be hidden permanently for
        // every record with no indication why.
        var operand = siblings.FirstOrDefault(d =>
            string.Equals(d.Key, operandKey, StringComparison.OrdinalIgnoreCase)
        );
        if (operand is null)
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                _l["customFields.visibilityRules.unknownOperand", new { key = operandKey }]
            );
        }

        // â”€â”€ R7: the operand must not be restricted for anyone â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
        //
        // LOAD-BEARING, not hygiene. The server holds values for restricted fields in memory on the
        // read path (values are loaded per owner with no definition predicate), so an evaluator CAN
        // read them — which would make the dependent field's presence an oracle for a value the caller
        // must not see. Evaluating over the restriction-filtered set instead would make a
        // presentation outcome vary by caller, which is the confusion R1 exists to prevent. Both
        // branches are wrong, so the configuration is refused instead.
        //
        // Global (not caller-scoped) for the same reason Tier 1's mirror check is: the restriction is
        // held by some other admin's role, not by the one authoring this rule.
        //
        // Fails OPEN when the permission resource cannot be resolved -- the ONE guard here that does,
        // because it is the only one depending on a cross-module lookup that can legitimately be
        // unresolvable. The in-module invariants below deliberately do not inherit that escape hatch
        // (ruling R18).
        var resource = _entityTypes.Get(target.EntityTypeKey)?.PermissionResource;
        if (resource is not null)
        {
            var restrictedAnywhere = await _fieldRestrictions.GetFieldsRestrictedByAnyoneAsync(
                resource,
                ct
            );
            if (restrictedAnywhere.Contains(operandKey))
            {
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    _l["customFields.visibilityRules.operandIsRestricted", new { key = operandKey }]
                );
            }
        }

        // â”€â”€ R3a: an operand may not itself be a rule target, and vice versa â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
        //
        // THE GUARD THAT MAKES SINGLE-PASS EVALUATION CORRECT, and the one whose absence is invisible.
        // If an operand could be hidden it would be skipped on save, so its post-merge value would
        // diverge from the value actually committed, and a dependent field's visibility would be
        // decided against a record state that never existed. Acyclicity does NOT prevent that -- a
        // two-edge chain on a perfectly acyclic graph reproduces it (worked counterexample in ruling
        // R3a). So chaining is refused outright, in both directions.
        var existing = await _ruleLoader.LoadAsync(siblings, null, ct);
        foreach (var other in existing)
        {
            if (excludeRuleId is { } excluded && other.RuleId == excluded)
            {
                continue;
            }

            // (a) something already governs this rule's operand -> the operand can be hidden
            if (string.Equals(other.TargetFieldKey, operandKey, StringComparison.OrdinalIgnoreCase))
            {
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    _l[
                        "customFields.visibilityRules.operandIsItselfRuled",
                        new { key = operandKey }
                    ]
                );
            }

            // (b) this rule's target is already someone else's operand -> making it hideable would
            // break THEIR rule's correctness, not this one's
            if (
                FieldVisibilityExpression.TryParse(
                    other.ExpressionJson,
                    out var otherExpression,
                    out _
                )
                && string.Equals(
                    otherExpression!.VisibleWhen.FieldKey,
                    target.Key,
                    StringComparison.OrdinalIgnoreCase
                )
            )
            {
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    _l["customFields.visibilityRules.targetIsAnOperand", new { key = target.Key }]
                );
            }
        }

        // â”€â”€ R17: bound the rules per field â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
        var onThisField = existing.Count(r =>
            string.Equals(r.TargetFieldKey, target.Key, StringComparison.OrdinalIgnoreCase)
            && (excludeRuleId is not { } ex || r.RuleId != ex)
        );
        if (onThisField >= MaxRulesPerField)
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                _l[
                    "customFields.visibilityRules.tooManyRules",
                    new { key = target.Key, max = MaxRulesPerField }
                ]
            );
        }

        return null;
    }
}
