using Core.Application.Abstractions;
using CustomFields.Application.DTOs;
using CustomFields.Application.Helpers;
using CustomFields.Application.ValueTypes;
using CustomFields.Application.VisibilityRules;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;

namespace CustomFields.Application.Queries;

/// <summary>
/// Represents the GetEntityCustomFieldValuesQueryHandler type.
/// </summary>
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
    private static Dictionary<
        string,
        IReadOnlyList<FieldVisibilityRuleDescriptor>
    > BuildDescriptorsByTargetKey(IReadOnlyList<FieldVisibilityRuleInput> ruleInputs)
    {
        var byKey = new Dictionary<string, IReadOnlyList<FieldVisibilityRuleDescriptor>>(
            StringComparer.OrdinalIgnoreCase
        );

        foreach (var input in ruleInputs)
        {
            if (input.RuleType != CustomFields.Domain.Enums.FieldVisibilityRuleType.Context)
            {
                continue;
            }

            if (
                !FieldVisibilityExpression.TryParse(input.ExpressionJson, out var expression, out _)
            )
            {
                continue;
            }

            var descriptor = new FieldVisibilityRuleDescriptor(
                expression!.VisibleWhen.FieldKey,
                FieldVisibilityExpression.ToWireOperator(expression.VisibleWhen.Operator),
                expression.VisibleWhen.Value,
                input.Priority
            );

            if (byKey.TryGetValue(input.TargetFieldKey, out var existing))
            {
                ((List<FieldVisibilityRuleDescriptor>)existing).Add(descriptor);
            }
            else
            {
                byKey[input.TargetFieldKey] = new List<FieldVisibilityRuleDescriptor>
                {
                    descriptor,
                };
            }
        }

        return byKey;
    }

    /// <summary>
    /// Safely projects a legacy custom field value into a client-facing scalar representation.
    /// Falls back to null when the value is absent or the value type is unmapped.
    /// </summary>
    /// <param name="definition">The parent custom field definition.</param>
    /// <param name="value">The custom field value record, if present.</param>
    /// <returns>The projected scalar value, or null.</returns>
    private object? ProjectScalar(CustomField definition, CustomFieldValue? value) =>
        value is not null
        && _registry.TryGet(definition.ValueType, out var handler)
        && handler is not null
            ? handler.Project(value.ToReader())
            : null;

    /// <summary>
    /// Safely projects an entity field value into a client-facing scalar representation.
    /// Falls back to null when the value is absent or the value type is unmapped.
    /// </summary>
    /// <param name="definition">The parent custom field definition.</param>
    /// <param name="value">The entity field value record, if present.</param>
    /// <returns>The projected scalar value, or null.</returns>
    private object? ProjectScalar(CustomField definition, EntityFieldValue? value) =>
        value is not null
        && _registry.TryGet(definition.ValueType, out var handler)
        && handler is not null
            ? handler.Project(value.ToReader())
            : null;

    /// <summary>
    /// Constructs the client response DTO for an individual custom field value,
    /// enforcing server-side conditional visibility and resolving reference picker hints.
    /// </summary>
    /// <param name="definition">The custom field definition.</param>
    /// <param name="scalar">The projected scalar value.</param>
    /// <param name="isHidden">Whether the field is hidden by active visibility rules.</param>
    /// <param name="rules">The client-facing visibility rule descriptors for conditional display.</param>
    /// <returns>The response DTO for the custom field value.</returns>
    private EntityCustomFieldValueResponse BuildResponse(
        CustomField definition,
        object? scalar,
        bool isHidden,
        IReadOnlyList<FieldVisibilityRuleDescriptor>? rules
    )
    {
        // Options list is always derived from CustomField.Options definition, regardless of which
        // storage model provided the scalar, because option definitions are authoritative.
        var options = _registry.OwnsOptions(definition.ValueType)
            ? CustomFieldOptionsParser.ParseOptions(definition.Options)
            : null;
        // Derived by the same parser from the same ownership gate, keeping English and Arabic aligned.
        var optionsAr = _registry.OwnsOptions(definition.ValueType)
            ? CustomFieldOptionsParser.ParseOptions(definition.OptionsAr)
            : null;

        var isMasked = false;
        var displayValue = isHidden ? null : scalar;
        if (
            !isHidden
            && definition.Sensitivity >= FieldSensitivity.Confidential
            && scalar is not null
            && !string.IsNullOrEmpty(scalar.ToString())
        )
        {
            isMasked = true;
            displayValue = "••••••••";
        }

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
            // Nulled when hidden, providing server-side confidentiality. Client rule evaluation
            // serves as a dynamic presentation hint.
            displayValue,
            isHidden,
            rules,
            // Entity reference picker hints: resolved through the registry capability helper.
            // Null for non-reference types, and preserved when hidden so clients can render controls once revealed.
            _registry.ResolveTargetEntityType(
                definition.ValueType,
                definition.ReferenceTargetEntityTypeKey
            ),
            definition.Sensitivity,
            isMasked
        );
    }
}
