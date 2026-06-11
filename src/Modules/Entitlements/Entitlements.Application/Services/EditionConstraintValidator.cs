
using Core.Application.Common;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Services;

/// <summary>
/// Validates the Iron Law: Child Edition ≤ Parent Edition.
///
/// Rules:
/// - Boolean: child cannot enable what parent doesn't have
/// - Numeric: child value cannot exceed parent value (-1 = unlimited > any)
/// - String: no constraint (business-rule specific)
/// </summary>
public sealed class EditionConstraintValidator : IEditionConstraintValidator
{
    private readonly ISubscriptionRepository _subscriptionRepo;
    private readonly IEditionRepository _editionRepo;

    public EditionConstraintValidator(
        ISubscriptionRepository subscriptionRepo,
        IEditionRepository editionRepo
    )
    {
        _subscriptionRepo = subscriptionRepo;
        _editionRepo = editionRepo;
    }

    public async Task<Result> ValidateEditionAssignmentAsync(
        Guid? parentTenantId,
        Guid editionId,
        CancellationToken ct = default
    )
    {
        if (parentTenantId == null)
            return Result.Success(); // Root tenants have no constraint

        var edition = await _editionRepo.GetWithFeaturesAsync(editionId, ct);
        if (edition == null)
            return Result.Failure(Error.NotFound("Edition.NotFound", "Edition not found."));

        var targetFeatures = edition
            .Features.Where(f => !string.IsNullOrEmpty(f.Feature?.Name))
            .ToDictionary(f => f.Feature!.Name, f => f.Value);

        return await ValidateAgainstParentAsync(parentTenantId, targetFeatures, ct);
    }

    public async Task<Result> ValidateAgainstParentAsync(
        Guid? parentTenantId,
        Dictionary<string, string> targetFeatures,
        CancellationToken ct = default
    )
    {
        if (parentTenantId == null)
            return Result.Success(); // Root tenants have no constraint

        // Get the parent's active subscription to know what limits they have
        var parentSubscription = await _subscriptionRepo.GetActiveBaseAsync(
            parentTenantId.Value,
            ct
        );

        // If parent has no active subscription, they effectively have NO features.
        if (parentSubscription == null)
        {
            if (targetFeatures.Any())
                return Result.Failure(
                    Error.Validation(
                        "Constraint.ParentHasNoSubscription",
                        "Parent tenant has no active subscription, so child cannot be assigned features."
                    )
                );

            return Result.Success();
        }

        // Get parent's features
        var parentEdition = await _editionRepo.GetWithFeaturesAsync(
            parentSubscription.EditionId,
            ct
        );
        var parentFeatures =
            parentEdition
                ?.Features.Where(f => !string.IsNullOrEmpty(f.Feature?.Name))
                .ToDictionary(f => f.Feature!.Name, f => f.Value)
            ?? new Dictionary<string, string>();

        // Check each target feature against parent features
        foreach (var kvp in targetFeatures)
        {
            var key = kvp.Key;
            var targetValue = kvp.Value;

            parentFeatures.TryGetValue(key, out string? parentValue);

            // Boolean check
            if (bool.TryParse(targetValue, out bool targetBool))
            {
                if (targetBool)
                {
                    // Child wants to enable a feature. Parent MUST have it enabled.
                    if (!bool.TryParse(parentValue, out bool parentBool) || !parentBool)
                        return Result.Failure(
                            Error.Validation(
                                "Constraint.Violation",
                                $"Cannot enable feature '{key}' because parent tenant does not have it enabled."
                            )
                        );
                }
            }
            // Numeric check
            else if (int.TryParse(targetValue, out int targetInt))
            {
                // Unrestricted special case: If child wants unlimited, parent MUST be unlimited.
                if (targetInt == -1)
                {
                    if (!int.TryParse(parentValue, out int pInt) || pInt != -1)
                        return Result.Failure(
                            Error.Validation(
                                "Constraint.Violation",
                                $"Cannot set unlimited (-1) for '{key}' because parent limits it to {parentValue}."
                            )
                        );
                }
                else
                {
                    // Regular number. Must be <= parent's number (unless parent is unlimited)
                    if (int.TryParse(parentValue, out int parentInt))
                    {
                        if (parentInt != -1 && targetInt > parentInt)
                            return Result.Failure(
                                Error.Validation(
                                    "Constraint.Violation",
                                    $"Value {targetInt} for '{key}' exceeds parent's limit of {parentInt}."
                                )
                            );
                    }
                    else
                    {
                        // Parent doesn't have a valid numeric value, so we treat it as 0
                        return Result.Failure(
                            Error.Validation(
                                "Constraint.Violation",
                                $"Value {targetInt} for '{key}' exceeds parent's limit (none allocated)."
                            )
                        );
                    }
                }
            }
            // String values are generally configuration rather than quotas
        }

        return Result.Success();
    }
}
