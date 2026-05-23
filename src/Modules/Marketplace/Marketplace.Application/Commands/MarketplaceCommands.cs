using Core.Application.Abstractions;
using Marketplace.Application.DTOs;

namespace Marketplace.Application.Commands;

// ═══════════════════════════════════════════════════════════════
//  DEVELOPER PROFILE COMMANDS
// ═══════════════════════════════════════════════════════════════

/// <summary>Registers a new developer profile for a tenant, enabling them to publish apps.
/// Requires the Marketplace.DeveloperPortal feature to be enabled for the tenant.
/// </summary>
public record RegisterDeveloperProfileCommand(
    Guid TenantId,
    string DeveloperName,
    string Website,
    string SupportEmail,
    string Bio
) : IRequest<Result<Guid>>, IRequireFeature
{
    public string RequiredFeatureName => "Marketplace.SubmitApps";
}

/// <summary>Updates an existing developer profile's public information.</summary>
public record UpdateDeveloperProfileCommand(
    Guid Id,
    string DeveloperName,
    string Website,
    string SupportEmail,
    string Bio
) : IRequest<Result<bool>>;

/// <summary>Admin-only command that marks a developer as verified, enabling paid app publishing.</summary>
public record VerifyDeveloperCommand(Guid Id) : IRequest<Result<bool>>;

// ═══════════════════════════════════════════════════════════════
//  APP LISTING COMMANDS
// ═══════════════════════════════════════════════════════════════

/// <summary>Creates a new app listing in the marketplace, optionally assigning categories.</summary>
public record CreateAppListingCommand(
    Guid PluginId,
    Guid DeveloperProfileId,
    string Name,
    string Tagline,
    string Description,
    string IconUrl,
    string Version,
    List<Guid>? CategoryIds
) : IRequest<Result<Guid>>;

/// <summary>Updates the metadata of an existing app listing (name, description, version, etc.).</summary>
public record UpdateAppListingCommand(
    Guid Id,
    string Name,
    string Tagline,
    string Description,
    string IconUrl,
    string Version
) : IRequest<Result<bool>>;

/// <summary>Makes an app listing visible in the public storefront.</summary>
public record PublishAppListingCommand(Guid Id) : IRequest<Result<bool>>;

/// <summary>Removes an app listing from the public storefront (does not delete).</summary>
public record UnpublishAppListingCommand(Guid Id) : IRequest<Result<bool>>;

/// <summary>Toggles the featured/promoted status of an app listing in the hero section.</summary>
public record FeatureAppListingCommand(Guid Id, bool IsFeatured) : IRequest<Result<bool>>;

/// <summary>Soft-deletes an app listing and all associated data.</summary>
public record DeleteAppListingCommand(Guid Id) : IRequest<Result<bool>>;

// ═══════════════════════════════════════════════════════════════
//  APP PRICING COMMANDS
// ═══════════════════════════════════════════════════════════════

/// <summary>Sets or updates the pricing configuration for an app listing (upsert behavior).</summary>
public record SetAppPricingCommand(
    Guid AppListingId,
    PricingModel Model,
    decimal Price,
    string Currency,
    int TrialDays
) : IRequest<Result<Guid>>;

// ═══════════════════════════════════════════════════════════════
//  APP CATEGORY COMMANDS
// ═══════════════════════════════════════════════════════════════

/// <summary>Creates a new marketplace category for organizing app listings.</summary>
public record CreateAppCategoryCommand(
    string NameEn,
    string NameAr,
    string Slug,
    string Icon,
    string Description,
    int SortOrder
) : IRequest<Result<Guid>>;

/// <summary>Updates an existing marketplace category's metadata.</summary>
public record UpdateAppCategoryCommand(
    Guid Id,
    string NameEn,
    string NameAr,
    string Slug,
    string Icon,
    string Description,
    int SortOrder
) : IRequest<Result<bool>>;

/// <summary>Soft-deletes a marketplace category (listings are unaffected).</summary>
public record DeleteAppCategoryCommand(Guid Id) : IRequest<Result<bool>>;

// ═══════════════════════════════════════════════════════════════
//  APP SUBMISSION COMMANDS
// ═══════════════════════════════════════════════════════════════

/// <summary>Submits a specific plugin version for marketplace review. Creates a review task.
/// Requires Marketplace.MaxPublishedApps quota check.
/// </summary>
public record SubmitAppForReviewCommand(
    Guid AppListingId,
    Guid PluginVersionId,
    string? ManifestJson = null
) : IRequest<Result<Guid>>, IRequireFeature
{
    public string RequiredFeatureName => "Marketplace.MaxListings";
}

/// <summary>Admin approves a submission, auto-publishing the listing to the storefront.</summary>
public record ApproveSubmissionCommand(Guid SubmissionId, string Feedback) : IRequest<Result<bool>>;

/// <summary>Admin rejects a submission with feedback — developer must fix and resubmit.</summary>
public record RejectSubmissionCommand(Guid SubmissionId, string Feedback) : IRequest<Result<bool>>;

/// <summary>Admin requests specific revisions before re-evaluation of the submission.</summary>
public record RequestRevisionsCommand(Guid SubmissionId, string Feedback) : IRequest<Result<bool>>;

// ═══════════════════════════════════════════════════════════════
//  APP REVIEW COMMANDS
// ═══════════════════════════════════════════════════════════════

/// <summary>Creates a new user review for an app listing (1–5 rating + text). One review per user per app.
/// Requires Marketplace.Reviews feature to be enabled.
/// </summary>
public record CreateAppReviewCommand(
    Guid AppListingId,
    Guid TenantId,
    Guid UserId,
    int Rating,
    string Title,
    string Content
) : IRequest<Result<Guid>>, IRequireFeature
{
    public string RequiredFeatureName => "Marketplace.Reviews";
}

/// <summary>Admin-moderates (soft-deletes) an inappropriate app review.</summary>
public record DeleteAppReviewCommand(Guid Id) : IRequest<Result<bool>>;

// ═══════════════════════════════════════════════════════════════
//  APP PURCHASE COMMANDS
// ═══════════════════════════════════════════════════════════════

/// <summary>Records a purchase transaction when a tenant buys/installs a paid app.
/// Requires Marketplace.Catalog feature to be enabled for the tenant.
/// </summary>
public record PurchaseAppCommand(
    Guid AppListingId,
    Guid TenantId
) : IRequest<Result<Guid>>, IRequireFeature
{
    public string RequiredFeatureName => "Marketplace.Enabled";
}
