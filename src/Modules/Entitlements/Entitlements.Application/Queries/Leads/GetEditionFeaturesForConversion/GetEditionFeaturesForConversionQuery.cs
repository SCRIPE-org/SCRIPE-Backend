using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Queries.Leads.GetEditionFeaturesForConversion;

/// <summary>
/// Returns all configurable features for a specific edition.
/// Used by the conversion wizard step 3 (Configure Features & Quotas).
/// Excludes marketing-only and system-only (IsVisibleInUI=false) features,
/// grouped by Category for the UI accordion display.
/// </summary>
public sealed record GetEditionFeaturesForConversionQuery(
    /// <summary>Encrypted edition ID.</summary>
    string EditionId
) : IQuery<Result<List<EditionFeatureForConversionGroup>>>;

/// <summary>A group of related features (by Category).</summary>
/// <summary>
/// Represents the EditionFeatureForConversionGroup type.
/// </summary>
public sealed record EditionFeatureForConversionGroup(
    /// <summary>Category name, e.g. "Modules", "Quotas", "Security", "Configuration".</summary>
    string Category,

    /// <summary>Features in this category, ordered by SortOrder.</summary>
    List<EditionFeatureForConversionItem> Features
);

/// <summary>A single configurable feature within the conversion wizard.</summary>
/// <summary>
/// Represents the EditionFeatureForConversionItem type.
/// </summary>
public sealed record EditionFeatureForConversionItem(
    /// <summary>Encrypted feature ID (used to create TenantFeatureOverride records).</summary>
    string FeatureId,

    /// <summary>Stable system key, e.g. "Identity.MaxAdminsPerTenant".</summary>
    string FeatureName,

    /// <summary>User-facing English display name.</summary>
    string DisplayNameEn,

    /// <summary>User-facing Arabic display name.</summary>
    string? DisplayNameAr,

    /// <summary>Value type: Boolean | Numeric | String.</summary>
    string ValueType,

    /// <summary>The edition's configured value for this feature (the starting point for overrides).</summary>
    string EditionValue,

    /// <summary>Feature-level default (fallback if neither edition nor override is set).</summary>
    string FeatureDefaultValue,

    /// <summary>Optional description of what this feature controls (English).</summary>
    string? Description,

    /// <summary>UI sort order within category.</summary>
    int SortOrder
);

/// <summary>Handler for GetEditionFeaturesForConversionQuery.</summary>
/// <summary>
/// Represents the GetEditionFeaturesForConversionQueryHandler type.
/// </summary>
public sealed class GetEditionFeaturesForConversionQueryHandler
    : IRequestHandler<GetEditionFeaturesForConversionQuery, Result<List<EditionFeatureForConversionGroup>>>
{
    private readonly IEditionRepository _editionRepo;
    private readonly IIdEncryptionService _idEncryption;

    public GetEditionFeaturesForConversionQueryHandler(
        IEditionRepository editionRepo,
        IIdEncryptionService idEncryption)
    {
        _editionRepo = editionRepo;
        _idEncryption = idEncryption;
    }

    public async Task<Result<List<EditionFeatureForConversionGroup>>> Handle(
        GetEditionFeaturesForConversionQuery request,
        CancellationToken ct)
    {
        var decryptedEditionId = _idEncryption.TryDecrypt(request.EditionId);
        if (decryptedEditionId is null || decryptedEditionId == Guid.Empty)
            return Error.Validation("invalid_edition_id", "Invalid edition ID.");
        var editionId = decryptedEditionId.Value;

        var edition = await _editionRepo.GetWithFeaturesAsync(editionId, ct);
        if (edition == null || edition.IsDeleted)
            return Error.NotFound("edition_not_found", "Edition not found.");

        // Filter: exclude marketing-only and UI-hidden features
        var configurable = edition.Features
            .Where(ef => !ef.Feature.IsMarketingOnly && ef.Feature.IsVisibleInUI)
            .OrderBy(ef => ef.Feature.Category ?? "Uncategorized")
            .ThenBy(ef => ef.Feature.SortOrder)
            .ThenBy(ef => ef.Feature.DisplayNameEn ?? ef.Feature.Name)
            .ToList();

        // Group by Category
        var groups = configurable
            .GroupBy(ef => ef.Feature.Category ?? "General")
            .OrderBy(g => g.Key)
            .Select(g => new EditionFeatureForConversionGroup(
                Category: g.Key,
                Features: g.Select(ef => new EditionFeatureForConversionItem(
                    FeatureId: _idEncryption.Encrypt(ef.FeatureId),
                    FeatureName: ef.Feature.Name,
                    DisplayNameEn: ef.Feature.DisplayNameEn ?? ef.Feature.Name,
                    DisplayNameAr: ef.Feature.DisplayNameAr,
                    ValueType: ef.Feature.ValueType.ToString(),
                    EditionValue: ef.Value,
                    FeatureDefaultValue: ef.Feature.DefaultValue,
                    Description: ef.Feature.Description,
                    SortOrder: ef.Feature.SortOrder
                )).ToList()
            ))
            .ToList();

        return groups;
    }
}
