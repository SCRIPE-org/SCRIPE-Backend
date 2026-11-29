using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;
using Marketplace.Application.DTOs;

namespace Marketplace.Application.Commands;

// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
//  DEVELOPER PROFILE COMMANDS
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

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
/// <summary>
/// Represents the RegisterDeveloperProfileCommand type.
/// </summary>
public sealed record RegisterDeveloperProfileCommand(
    Guid TenantId,
    string DeveloperName,
    string Website,
    string SupportEmail,
    string Bio
) : ICommand<Guid>, IRequireFeature, IInvalidatesCache, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string[] CachePrefixesToInvalidate => ["RegisterDeveloperProfile:"];

    public string RequiredFeatureName => "Marketplace.SubmitApps";
}

/// <summary>Updates an existing developer profile's public information.</summary>
/// <summary>
/// Represents the UpdateDeveloperProfileCommand type.
/// </summary>
public sealed record UpdateDeveloperProfileCommand(
    Guid Id,
    string DeveloperName,
    string Website,
    string SupportEmail,
    string Bio
) : ICommand<bool>, IHasRestrictableFields, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public byte[]? RowVersion { get; set; }

    /// <summary>
    /// FLS write-path enforcement resource key -- matches the "developerprofile" key
    /// <c>RestrictedFieldsAuthorizationFilter</c> derives from
    /// <c>DeveloperProfileController</c> (no <c>[Resource]</c> override). Guards
    /// <see cref="DeveloperName"/>, <see cref="SupportEmail"/>, and <see cref="Bio"/> -- all
    /// mandatory fields with no nullable/omission-clears component, so precision is free here.
    /// <see cref="Website"/> is a public URL, not a restriction candidate.
    /// </summary>
    public string RestrictableResource => "developerprofile";
}

/// <summary>Admin-only command that marks a developer as verified, enabling paid app publishing.</summary>
/// <summary>
/// Represents the VerifyDeveloperCommand type.
/// </summary>
public sealed record VerifyDeveloperCommand(Guid Id) : ICommand<bool>, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
//  APP LISTING COMMANDS
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

/// <summary>Creates a new app listing in the marketplace, optionally assigning categories.</summary>
/// <param name="DeveloperProfileId">
/// SECURITY: <see cref="CreateAppListingCommandHandler"/> verifies this profile actually
/// belongs to the caller's own tenant (not just that it exists) before allowing the listing
/// to be created under it -- a caller must not be able to publish a listing that appears to
/// belong to another developer.
/// </param>
/// <summary>
/// Represents the CreateAppListingCommand type.
/// </summary>
public sealed record CreateAppListingCommand(
    Guid PluginId,
    Guid DeveloperProfileId,
    string Name,
    string Tagline,
    string Description,
    string IconUrl,
    string Version,
    List<Guid>? CategoryIds
) : ICommand<Guid>, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

/// <summary>Updates the metadata of an existing app listing (name, description, version, etc.).</summary>
/// <summary>
/// Represents the UpdateAppListingCommand type.
/// </summary>
public sealed record UpdateAppListingCommand(
    Guid Id,
    string Name,
    string Tagline,
    string Description,
    string IconUrl,
    string Version
) : ICommand<bool>, IHasRestrictableFields, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public byte[]? RowVersion { get; set; }

    /// <summary>
    /// FLS write-path enforcement resource key -- matches the "appcatalog" key
    /// <c>RestrictedFieldsAuthorizationFilter</c> derives from <c>AppCatalogController</c> (no
    /// <c>[Resource]</c> override -- shared with <see cref="SetAppPricingCommand"/>, which the
    /// same controller also fronts, so a restriction on this key affects both writes). Guards
    /// <see cref="Description"/>, a mandatory field with no nullable/omission-clears component.
    /// <see cref="Name"/>, <see cref="Tagline"/>, <see cref="IconUrl"/>, and
    /// <see cref="Version"/> are cosmetic metadata, not restriction candidates.
    /// </summary>
    public string RestrictableResource => "appcatalog";
}

/// <summary>Makes an app listing visible in the public storefront.</summary>
/// <summary>
/// Represents the PublishAppListingCommand type.
/// </summary>
public sealed record PublishAppListingCommand(Guid Id) : ICommand<bool>, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

/// <summary>Removes an app listing from the public storefront (does not delete).</summary>
/// <summary>
/// Represents the UnpublishAppListingCommand type.
/// </summary>
public sealed record UnpublishAppListingCommand(Guid Id) : ICommand<bool>, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

/// <summary>Toggles the featured/promoted status of an app listing in the hero section.</summary>
/// <summary>
/// Represents the FeatureAppListingCommand type.
/// </summary>
public sealed record FeatureAppListingCommand(Guid Id, bool IsFeatured)
    : ICommand<bool>,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

/// <summary>Soft-deletes an app listing and all associated data.</summary>
/// <summary>
/// Represents the DeleteAppListingCommand type.
/// </summary>
public sealed record DeleteAppListingCommand(Guid Id) : ICommand<bool>, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
//  APP PRICING COMMANDS
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

/// <summary>Sets or updates the pricing configuration for an app listing (upsert behavior).</summary>
/// <remarks>
/// <see cref="Price"/>, <see cref="Currency"/>, and <see cref="TrialDays"/> are all non-nullable
/// on this command record -- there is no per-field presence signal structurally possible, so no
/// individual property maps to "the price was actually sent" the way
/// <see cref="IHasRestrictableFields"/> requires. Implements <see cref="IBlanketRestrictedWrite"/>
/// instead, same reasoning as <c>SetEditionPricesCommand</c>: any FLS restriction configured on
/// the resolved resource refuses the entire write. Resource key is "appcatalog" --
/// <c>AppCatalogController</c> carries no <c>[Resource]</c> attribute, so it resolves via the
/// fallback and is shared with <see cref="UpdateAppListingCommand"/>, which the same controller
/// also fronts -- a restriction on this key affects both writes.
/// </remarks>
/// <summary>
/// Represents the SetAppPricingCommand type.
/// </summary>
public sealed record SetAppPricingCommand(
    Guid AppListingId,
    PricingModel Model,
    decimal Price,
    string Currency,
    int TrialDays
) : ICommand<Guid>, IBlanketRestrictedWrite, IIdempotentCommand
{
    public byte[]? RowVersion { get; set; }
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RestrictableResource => "appcatalog";
}

// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
//  APP CATEGORY COMMANDS
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

/// <summary>Creates a new marketplace category for organizing app listings.</summary>
/// <summary>
/// Represents the CreateAppCategoryCommand type.
/// </summary>
public sealed record CreateAppCategoryCommand(
    string NameEn,
    string NameAr,
    string Slug,
    string Icon,
    string Description,
    int SortOrder
) : ICommand<Guid>, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

/// <summary>Updates an existing marketplace category's metadata.</summary>
/// <summary>
/// Represents the UpdateAppCategoryCommand type.
/// </summary>
public sealed record UpdateAppCategoryCommand(
    Guid Id,
    string NameEn,
    string NameAr,
    string Slug,
    string Icon,
    string Description,
    int SortOrder
) : ICommand<bool>, IHasRestrictableFields, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public byte[]? RowVersion { get; set; }

    /// <summary>
    /// FLS write-path enforcement resource key -- matches the "appcategory" key
    /// <c>RestrictedFieldsAuthorizationFilter</c> derives from <c>AppCategoryController</c> (no
    /// <c>[Resource]</c> override). Low-sensitivity taxonomy row -- <see cref="Description"/> is
    /// wired as the restrictable field for consistency with the rest of this resource; a
    /// mandatory field with no nullable/omission-clears component.
    /// </summary>
    public string RestrictableResource => "appcategory";
}

/// <summary>Soft-deletes a marketplace category (listings are unaffected).</summary>
/// <summary>
/// Represents the DeleteAppCategoryCommand type.
/// </summary>
public sealed record DeleteAppCategoryCommand(Guid Id) : ICommand<bool>, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
//  APP SUBMISSION COMMANDS
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

/// <summary>Submits a specific plugin version for marketplace review. Creates a review task.
/// Requires Marketplace.MaxPublishedApps quota check.
/// </summary>
public sealed record SubmitAppForReviewCommand(
    Guid AppListingId,
    Guid PluginVersionId,
    string? ManifestJson = null
) : ICommand<Guid>, IRequireFeature, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Marketplace.SubmitApps";
}

/// <summary>Admin approves a submission, auto-publishing the listing to the storefront.</summary>
/// <summary>
/// Represents the ApproveSubmissionCommand type.
/// </summary>
public sealed record ApproveSubmissionCommand(Guid SubmissionId, string Feedback)
    : ICommand<bool>,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

/// <summary>Admin rejects a submission with feedback — developer must fix and resubmit.</summary>
/// <summary>
/// Represents the RejectSubmissionCommand type.
/// </summary>
public sealed record RejectSubmissionCommand(Guid SubmissionId, string Feedback)
    : ICommand<bool>,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

/// <summary>Admin requests specific revisions before re-evaluation of the submission.</summary>
/// <summary>
/// Represents the RequestRevisionsCommand type.
/// </summary>
public sealed record RequestRevisionsCommand(Guid SubmissionId, string Feedback)
    : ICommand<bool>,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
//  APP REVIEW COMMANDS
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

/// <summary>Creates a new user review for an app listing (1â€“5 rating + text). One review per user per app.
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
/// <summary>
/// Represents the CreateAppReviewCommand type.
/// </summary>
public sealed record CreateAppReviewCommand(
    Guid AppListingId,
    Guid TenantId,
    Guid UserId,
    int Rating,
    string Title,
    string Content
) : ICommand<Guid>, IRequireFeature, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Marketplace.Reviews";
}

/// <summary>Admin-moderates (soft-deletes) an inappropriate app review.</summary>
/// <summary>
/// Represents the DeleteAppReviewCommand type.
/// </summary>
public sealed record DeleteAppReviewCommand(Guid Id) : ICommand<bool>, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
//  APP PURCHASE COMMANDS
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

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
/// <summary>
/// Represents the PurchaseAppCommand type.
/// </summary>
public sealed record PurchaseAppCommand(Guid AppListingId, Guid TenantId)
    : ICommand<Guid>,
        IRequireFeature,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Marketplace.Enabled";
}
