using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Application.VisibilityRules;
using CustomFields.Domain.Entities;

namespace CustomFields.Application.Commands;

/// <summary>
/// Represents the UpdateCustomFieldCommandHandler type.
/// </summary>
public sealed partial class UpdateCustomFieldCommandHandler
{
    private sealed partial class UpdateCustomFieldValidator
    {
        private async Task<Result> ValidateRulesInvariantsAsync(
            CustomField entity,
            UpdateCustomFieldCommand request,
            CancellationToken ct
        )
        {
            var becomingRequired = request.IsRequired && !entity.IsRequired;
            var becomingInactive = !request.IsActive && entity.IsActive;
            if (!becomingRequired && !becomingInactive)
            {
                return Result.Success();
            }

            var siblings = await _repository.GetActiveByEntityTypeAsync(entity.EntityTypeKey, ct);
            var rules = await _visibilityRules.LoadAsync(siblings, null, ct);

            if (
                becomingRequired
                && rules.Any(r =>
                    string.Equals(r.TargetFieldKey, entity.Key, StringComparison.OrdinalIgnoreCase)
                )
            )
            {
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    _l[
                        "customFields.visibilityRules.cannotRequireRuledField",
                        new { key = entity.Key }
                    ]
                );
            }

            if (becomingInactive)
            {
                var dependents = rules
                    .Where(r =>
                        FieldVisibilityExpression.TryParse(
                            r.ExpressionJson,
                            out var expression,
                            out _
                        )
                        && string.Equals(
                            expression!.VisibleWhen.FieldKey,
                            entity.Key,
                            StringComparison.OrdinalIgnoreCase
                        )
                    )
                    .Select(r => r.TargetFieldKey)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();
                if (dependents.Count > 0)
                {
                    return Error.Validation(
                        ErrorCodes.ValidationFailed,
                        _l[
                            "customFields.visibilityRules.operandStillInUse",
                            new { key = entity.Key, fields = string.Join(", ", dependents) }
                        ]
                    );
                }
            }

            return Result.Success();
        }
    }
}
