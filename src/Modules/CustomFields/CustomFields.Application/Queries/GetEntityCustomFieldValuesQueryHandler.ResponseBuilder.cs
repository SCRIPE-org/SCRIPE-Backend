using Core.Application.Abstractions;
using CustomFields.Application.DTOs;
using CustomFields.Application.Helpers;
using CustomFields.Application.ValueTypes;
using CustomFields.Application.VisibilityRules;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;

namespace CustomFields.Application.Queries;

public sealed partial class GetEntityCustomFieldValuesQueryHandler
{
    /// <summary>
    /// Groups the loaded rules by target field, as the client-facing descriptor shape.
    ///
    /// A rule that cannot be PARSED contributes no descriptor, on purpose. The evaluator has already
    /// hidden its target server-side (a malformed rule hides, it does not get ignored), and shipping an
    /// unreadable expression to the client would only let it draw a different conclusion from the same
    /// broken data. The field stays hidden and the operator sees the reason in the logs.
    /// </summary>
    private static Dictionary<string, IReadOnlyList<FieldVisibilityRuleDescriptor>>
        BuildDescriptorsByTargetKey(IReadOnlyList<FieldVisibilityRuleInput> ruleInputs)
    {
        var byKey = new Dictionary<string, IReadOnlyList<FieldVisibilityRuleDescriptor>>(
            StringComparer.OrdinalIgnoreCase);

        foreach (var input in ruleInputs)
        {
            if (input.RuleType != CustomFields.Domain.Enums.FieldVisibilityRuleType.Context)
            {
                continue;
            }

            if (!FieldVisibilityExpression.TryParse(input.ExpressionJson, out var expression, out _))
            {
                continue;
            }

            var descriptor = new FieldVisibilityRuleDescriptor(
                expression!.VisibleWhen.FieldKey,
                FieldVisibilityExpression.ToWireOperator(expression.VisibleWhen.Operator),
                expression.VisibleWhen.Value,
                input.Priority);

            if (byKey.TryGetValue(input.TargetFieldKey, out var existing))
            {
                ((List<FieldVisibilityRuleDescriptor>)existing).Add(descriptor);
            }
            else
            {
                byKey[input.TargetFieldKey] = new List<FieldVisibilityRuleDescriptor> { descriptor };
            }
        }

        return byKey;
    }

    // TryGet (not Get): a GET has no user input to reject on an unmapped ValueType --
    // unlike the write side's clean 400, there's nothing here to return a Validation
    // error for. Get() throwing InvalidOperationException would turn one corrupt/
    // out-of-range persisted ValueType into an unhandled 500 for the whole request.
    // Falling back to null instead reproduces CustomFieldScalarExtractor's deleted
    // `_ => null` default arm exactly -- true zero-behavior-change, not just
    // "faithful port that happens to change this one edge case" (task-8 review Item 1).
    private object? ProjectScalar(CustomField definition, CustomFieldValue? value) =>
        value is not null && _registry.TryGet(definition.ValueType, out var handler) && handler is not null
            ? handler.Project(value.ToReader())
            : null;

    private object? ProjectScalar(CustomField definition, EntityFieldValue? value) =>
        value is not null && _registry.TryGet(definition.ValueType, out var handler) && handler is not null
            ? handler.Project(value.ToReader())
            : null;

    private EntityCustomFieldValueResponse BuildResponse(
        CustomField definition,
        object? scalar,
        bool isHidden,
        IReadOnlyList<FieldVisibilityRuleDescriptor>? rules)
    {
        // D18: options list ALWAYS from CustomField.Options, regardless of which
        // shape the scalar came from -- FieldOption rows go stale on any post-creation
        // Options edit (D14, Step 1.3), so they are never a safe source for this list.
        // Wave 2 Step 2.1 Task 9: registry-driven Options-ownership check
        // (SelectOptionsOwnership.OwnsOptions), replacing the hardcoded
        // `== CustomFieldValueType.Select` this gate used to compare directly.
        var options = _registry.OwnsOptions(definition.ValueType)
            ? CustomFieldOptionsParser.ParseOptions(definition.Options)
            : null;
        // Derived by the SAME parser from the SAME ownership gate, so the two lists cannot drift out
        // of positional alignment.
        var optionsAr = _registry.OwnsOptions(definition.ValueType)
            ? CustomFieldOptionsParser.ParseOptions(definition.OptionsAr)
            : null;

        return new EntityCustomFieldValueResponse(
            _idEncryption.Encrypt(definition.Id),
            definition.Key,
            definition.LabelEn,
            definition.LabelAr,
            definition.PlaceholderEn,
            definition.PlaceholderAr,
            definition.ValueType,
            definition.IsRequired,
            options,
            optionsAr,
            definition.SortOrder,
            // NULLED when hidden, which is the server-side control. The client's own evaluation of the
            // rules below is a rendering hint layered on top, never the boundary -- exactly the
            // relationship Tier 1's client-side column filtering has to its server-side filter.
            isHidden ? null : scalar,
            isHidden,
            rules,
            // Wave 4 follow-up: what a reference field's picker should offer. Resolved through the same
            // registry-driven capability helper the write side's gate uses, so the type a client is
            // offered and the type its submission is checked against can never be two different
            // answers. Null for every non-reference type, so this needs no ValueType branch here --
            // and NOT gated on isHidden: a hidden field's VALUE is withheld, but its shape still
            // travels (the rules do too, right above), because the client has to be able to render the
            // control the moment a rule reveals it.
            _registry.ResolveTargetEntityType(definition.ValueType, definition.ReferenceTargetEntityTypeKey));
    }
}
