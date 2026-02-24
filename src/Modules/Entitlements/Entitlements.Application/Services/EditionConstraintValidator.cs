using Core.Application.Common;
using Core.Application.Localization;
using Entitlements.Domain.Entities;

namespace Entitlements.Application.Services;

/// <summary>
/// Validates the Iron Law: Child Edition ≤ Parent Edition.
///
/// Rules:
/// - Boolean: child cannot enable what parent doesn't have
/// - Numeric: child value cannot exceed parent value (-1 = unlimited > any)
/// - String: no constraint (business-rule specific)
/// </summary>
public static class EditionConstraintValidator
{
    /// <summary>
    /// Validate that all features in the child edition do not exceed
    /// the corresponding features in the parent edition.
    /// </summary>
    /// <returns>A Result indicating success or the first constraint violation found.</returns>
    public static Result Validate(
        IReadOnlyList<EditionFeature> childFeatures,
        IReadOnlyList<EditionFeature> parentFeatures,
        IReadOnlyList<Feature> featureCatalog
    )
    {
        // Build parent feature map: FeatureId → Value
        var parentMap = parentFeatures
            .Where(ef => !ef.IsDeleted)
            .ToDictionary(ef => ef.FeatureId, ef => ef.Value);

        // Build feature catalog map for value type lookups
        var featureMap = featureCatalog.ToDictionary(f => f.Id, f => f);

        foreach (var childFeature in childFeatures.Where(ef => !ef.IsDeleted))
        {
            if (!featureMap.TryGetValue(childFeature.FeatureId, out var feature))
                continue;

            // Check if parent has this feature configured
            if (!parentMap.TryGetValue(childFeature.FeatureId, out var parentValue))
            {
                // Parent doesn't have this feature configured.
                // Fall back to the feature's default value as the parent constraint.
                parentValue = feature.DefaultValue;
            }

            var violation = CheckConstraint(
                feature.Name,
                feature.ValueType,
                childFeature.Value,
                parentValue
            );

            if (violation != null)
                return Error.Validation(ErrorCodes.ValidationFailed, violation);
        }

        return Result.Success();
    }

    private static string? CheckConstraint(
        string featureName,
        FeatureValueType valueType,
        string childValue,
        string parentValue
    )
    {
        return valueType switch
        {
            FeatureValueType.Boolean => CheckBoolean(featureName, childValue, parentValue),
            FeatureValueType.Numeric => CheckNumeric(featureName, childValue, parentValue),
            _ => null, // String: no automatic constraint
        };
    }

    /// <summary>
    /// Boolean constraint: child can only be "true" if parent is "true".
    /// Child can always be "false" (disabling is always OK).
    /// </summary>
    private static string? CheckBoolean(string featureName, string childValue, string parentValue)
    {
        if (childValue == "true" && parentValue != "true")
        {
            return $"Cannot enable '{featureName}' — parent edition does not have this feature enabled.";
        }

        return null;
    }

    /// <summary>
    /// Numeric constraint: child value ≤ parent value.
    /// -1 (unlimited) > any positive number.
    /// </summary>
    private static string? CheckNumeric(string featureName, string childValue, string parentValue)
    {
        if (!int.TryParse(childValue, out var childInt))
            return $"Invalid numeric value for '{featureName}': '{childValue}'.";
        if (!int.TryParse(parentValue, out var parentInt))
            return null; // Can't validate if parent value is not parseable

        // -1 = unlimited
        if (parentInt == -1)
            return null; // Parent is unlimited, child can be anything

        if (childInt == -1)
            return $"Cannot set '{featureName}' to unlimited — parent edition limits it to {parentInt}.";

        if (childInt > parentInt)
            return $"Cannot set '{featureName}' to {childInt} — parent edition limits it to {parentInt}.";

        return null;
    }
}
