

namespace Entitlements.Application.DTOs;

/// <summary>
/// A category of features within a module group.
/// </summary>
public sealed record FeatureCategoryGroup(
    string Category,
    IReadOnlyList<FeatureListResponse> Features
);

/// <summary>
/// Response DTO for features grouped by Module → Category.
/// Returned by GET /Features/grouped — no client-side grouping needed.
/// </summary>
public sealed record FeatureModuleGroup(
    string Module,
    IReadOnlyList<FeatureCategoryGroup> Categories
);
