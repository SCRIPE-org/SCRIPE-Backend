using Core.Application.Caching;
using Core.Application.Abstractions;
using Marketplace.Application.DTOs;

namespace Marketplace.Application.Commands;

// ═══════════════════════════════════════════════════════════════
//  DEVELOPER PROFILE COMMANDS
// ═══════════════════════════════════════════════════════════════

/// <summary>Registers a new developer profile for a tenant, enabling them to publish apps.
/// Requires the Marketplace.DeveloperPortal feature to be enabled for the tenant.
/// </summary>
/// <param name="TenantId">
/// SECURITY: not trusted. <see cref="RegisterDeveloperProfileCommandHandler"/> ignores this
/// value and always derives the real tenant from the caller's authenticated session
/// (<c>ICurrentUser.TenantId</c>) -- a client-supplied value here would let any caller
/// register/impersonate a developer profile under another tenant's identity. Kept on the
/// wire contract only because this handler cannot change the Host controller's request shape.
/// </param>
public sealed record RegisterDeveloperProfileCommand(
    Guid TenantId,
    string DeveloperName,
    string Website,
    string SupportEmail,
    string Bio
) : ICommand<Guid>, IRequireFeature, IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["RegisterDeveloperProfile:"];

    public string RequiredFeatureName => "Marketplace.SubmitApps";
}

/// <summary>Updates an existing developer profile's public information.</summary>
public sealed record UpdateDeveloperProfileCommand(
    Guid Id,
    string DeveloperName,
    string Website,
    string SupportEmail,
    string Bio
) : ICommand<bool>
{ public byte[]? RowVersion { get; set; } }

/// <summary>Admin-only command that marks a developer as verified, enabling paid app publishing.</summary>
public sealed record VerifyDeveloperCommand(Guid Id) : ICommand<bool>;

// ═══════════════════════════════════════════════════════════════
//  APP LISTING COMMANDS
// ═══════════════════════════════════════════════════════════════

/// <summary>Creates a new app listing in the marketplace, optionally assigning categories.</summary>
/// <param name="DeveloperProfileId">
/// SECURITY: <see cref="CreateAppListingCommandHandler"/> verifies this profile actually
/// belongs to the caller's own tenant (not just that it exists) before allowing the listing
/// to be created under it -- a caller must not be able to publish a listing that appears to
/// belong to another developer.
/// </param>
public sealed record CreateAppListingCommand(
    Guid PluginId,
    Guid DeveloperProfileId,
    string Name,
    string Tagline,
    string Description,
    string IconUrl,
    string Version,
    List<Guid>? CategoryIds
) : ICommand<Guid>;

/// <summary>Updates the metadata of an existing app listing (name, description, version, etc.).</summary>
public sealed record UpdateAppListingCommand(
    Guid Id,
    string Name,
    string Tagline,
    string Description,
    string IconUrl,
    string Version
) : ICommand<bool>
{ public byte[]? RowVersion { get; set; } }

/// <summary>Makes an app listing visible in the public storefront.</summary>
public sealed record PublishAppListingCommand(Guid Id) : ICommand<bool>;

/// <summary>Removes an app listing from the public storefront (does not delete).</summary>
public sealed record UnpublishAppListingCommand(Guid Id) : ICommand<bool>;

/// <summary>Toggles the featured/promoted status of an app listing in the hero section.</summary>
public sealed record FeatureAppListingCommand(Guid Id, bool IsFeatured) : ICommand<bool>;

/// <summary>Soft-deletes an app listing and all associated data.</summary>
public sealed record DeleteAppListingCommand(Guid Id) : ICommand<bool>;

// ═══════════════════════════════════════════════════════════════
//  APP PRICING COMMANDS
// ═══════════════════════════════════════════════════════════════

/// <summary>Sets or updates the pricing configuration for an app listing (upsert behavior).</summary>
public sealed record SetAppPricingCommand(
    Guid AppListingId,
    PricingModel Model,
    decimal Price,
    string Currency,
    int TrialDays
) : ICommand<Guid>;

// ═══════════════════════════════════════════════════════════════
//  APP CATEGORY COMMANDS
// ═══════════════════════════════════════════════════════════════

/// <summary>Creates a new marketplace category for organizing app listings.</summary>
public sealed record CreateAppCategoryCommand(
    string NameEn,
    string NameAr,
    string Slug,
    string Icon,
    string Description,
    int SortOrder
) : ICommand<Guid>;

/// <summary>Updates an existing marketplace category's metadata.</summary>
public sealed record UpdateAppCategoryCommand(
    Guid Id,
    string NameEn,
    string NameAr,
    string Slug,
    string Icon,
    string Description,
    int SortOrder
) : ICommand<bool>
{ public byte[]? RowVersion { get; set; } }

/// <summary>Soft-deletes a marketplace category (listings are unaffected).</summary>
public sealed record DeleteAppCategoryCommand(Guid Id) : ICommand<bool>;

// ═══════════════════════════════════════════════════════════════
//  APP SUBMISSION COMMANDS
// ═══════════════════════════════════════════════════════════════

/// <summary>Submits a specific plugin version for marketplace review. Creates a review task.
/// Requires Marketplace.MaxPublishedApps quota check.
/// </summary>
public sealed record SubmitAppForReviewCommand(
    Guid AppListingId,
    Guid PluginVersionId,
    string? ManifestJson = null
) : ICommand<Guid>, IRequireFeature
{
    public string RequiredFeatureName => "Marketplace.SubmitApps";
}

/// <summary>Admin approves a submission, auto-publishing the listing to the storefront.</summary>
public sealed record ApproveSubmissionCommand(Guid SubmissionId, string Feedback) : ICommand<bool>;

/// <summary>Admin rejects a submission with feedback — developer must fix and resubmit.</summary>
public sealed record RejectSubmissionCommand(Guid SubmissionId, string Feedback) : ICommand<bool>;

/// <summary>Admin requests specific revisions before re-evaluation of the submission.</summary>
public sealed record RequestRevisionsCommand(Guid SubmissionId, string Feedback) : ICommand<bool>;

// ═══════════════════════════════════════════════════════════════
//  APP REVIEW COMMANDS
// ═══════════════════════════════════════════════════════════════

/// <summary>Creates a new user review for an app listing (1–5 rating + text). One review per user per app.
/// Requires Marketplace.Reviews feature to be enabled.
/// </summary>
/// <param name="TenantId">
/// SECURITY: not trusted. <see cref="CreateAppReviewCommandHandler"/> ignores this value and
/// always derives the real tenant/user from the caller's authenticated session
/// (<c>ICurrentUser</c>) -- a client-supplied value here would let any caller post a review
/// attributed to any tenant/user of their choosing. Kept on the wire contract only because
/// this handler cannot change the Host controller's request shape.
/// </param>
/// <param name="UserId">SECURITY: not trusted -- see <paramref name="TenantId"/>.</param>
public sealed record CreateAppReviewCommand(
    Guid AppListingId,
    Guid TenantId,
    Guid UserId,
    int Rating,
    string Title,
    string Content
) : ICommand<Guid>, IRequireFeature
{
    public string RequiredFeatureName => "Marketplace.Reviews";
}

/// <summary>Admin-moderates (soft-deletes) an inappropriate app review.</summary>
public sealed record DeleteAppReviewCommand(Guid Id) : ICommand<bool>;

// ═══════════════════════════════════════════════════════════════
//  APP PURCHASE COMMANDS
// ═══════════════════════════════════════════════════════════════

/// <summary>Records a purchase transaction when a tenant buys/installs a paid app.
/// Requires Marketplace.Catalog feature to be enabled for the tenant.
/// </summary>
/// <param name="TenantId">
/// SECURITY [FINANCIAL]: not trusted. <see cref="PurchaseAppCommandHandler"/> ignores this
/// value and always derives the real tenant from the caller's authenticated session
/// (<c>ICurrentUser.TenantId</c>) -- the charged AmountPaid is already server-derived from
/// AppPricing (safe), but a client-supplied TenantId here would let any caller attribute the
/// purchase/install record to another tenant. Kept on the wire contract only because this
/// handler cannot change the Host controller's request shape.
/// </param>
public sealed record PurchaseAppCommand(
    Guid AppListingId,
    Guid TenantId
) : ICommand<Guid>, IRequireFeature
{
    public string RequiredFeatureName => "Marketplace.Enabled";
}
