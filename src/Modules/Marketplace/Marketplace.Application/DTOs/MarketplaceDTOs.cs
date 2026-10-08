// FILE-EXCEPTION: file length
namespace Marketplace.Application.DTOs;

// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
//  DEVELOPER PROFILE DTOs
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

/// <summary>Full detail response for a developer profile (used in GET by ID).</summary>
/// <param name="Id">Encrypted developer profile ID.</param>
/// <param name="TenantId">The tenant that owns this developer profile.</param>
/// <param name="DeveloperName">Public display name of the developer.</param>
/// <param name="Website">Developer's website URL.</param>
/// <param name="SupportEmail">Support contact email.</param>
/// <param name="Bio">Developer biography text.</param>
/// <param name="IsVerified">Whether the developer has been admin-verified.</param>
/// <param name="StripeConnectAccountId">Stripe Connect account for payouts.</param>
/// <param name="AppCount">Total number of app listings by this developer.</param>
/// <param name="CreatedAt">UTC timestamp when the profile was created.</param>
/// <summary>
/// Represents the DeveloperProfileResponse type.
/// </summary>
public record DeveloperProfileResponse(
    string Id,
    string TenantId,
    string DeveloperName,
    string Website,
    string SupportEmail,
    string Bio,
    bool IsVerified,
    string StripeConnectAccountId,
    int AppCount,
    DateTime CreatedAt
);

/// <summary>Lightweight list item for developer profile grids.</summary>
/// <param name="Id">Encrypted developer profile ID.</param>
/// <param name="DeveloperName">Public display name.</param>
/// <param name="SupportEmail">Support email address.</param>
/// <param name="IsVerified">Verification status badge.</param>
/// <param name="AppCount">Total published apps.</param>
/// <param name="CreatedAt">Registration date.</param>
/// <summary>
/// Represents the DeveloperProfileListResponse type.
/// </summary>
public record DeveloperProfileListResponse(
    string Id,
    string DeveloperName,
    string SupportEmail,
    bool IsVerified,
    int AppCount,
    DateTime CreatedAt
);

/// <summary>Input DTO for registering a new developer profile.</summary>
/// <param name="TenantId">Tenant registering as a developer.</param>
/// <param name="DeveloperName">Desired display name.</param>
/// <param name="Website">Developer website URL.</param>
/// <param name="SupportEmail">Support contact email.</param>
/// <param name="Bio">Developer biography.</param>
/// <summary>
/// Represents the CreateDeveloperProfileRequest type.
/// </summary>
public record CreateDeveloperProfileRequest(
    string TenantId,
    string DeveloperName,
    string Website,
    string SupportEmail,
    string Bio
);

/// <summary>Input DTO for updating an existing developer profile.</summary>
/// <param name="DeveloperName">Updated display name.</param>
/// <param name="Website">Updated website URL.</param>
/// <param name="SupportEmail">Updated support email.</param>
/// <param name="Bio">Updated biography text.</param>
/// <summary>
/// Represents the UpdateDeveloperProfileRequest type.
/// </summary>
public record UpdateDeveloperProfileRequest(
    string DeveloperName,
    string Website,
    string SupportEmail,
    string Bio
)
{ public byte[]? RowVersion { get; set; } }

// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
//  APP LISTING DTOs
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

/// <summary>Full detail response for an app listing (used in GET by ID and detail pages).</summary>
/// <param name="Id">Encrypted listing ID.</param>
/// <param name="PluginId">Associated Plugin module plugin ID.</param>
/// <param name="DeveloperProfileId">Developer who owns this listing.</param>
/// <param name="DeveloperName">Developer's display name (denormalized for convenience).</param>
/// <param name="Name">App display name.</param>
/// <param name="Tagline">Short marketing tagline.</param>
/// <param name="Description">Full app description (rich text).</param>
/// <param name="IconUrl">App icon image URL.</param>
/// <param name="Version">Current version string.</param>
/// <param name="IsPublished">Whether visible in the storefront.</param>
/// <param name="IsFeatured">Whether promoted in the hero section.</param>
/// <param name="AverageRating">Denormalized average rating (1.0â€“5.0).</param>
/// <param name="ReviewCount">Total number of user reviews.</param>
/// <param name="TotalInstalls">Cumulative install count.</param>
/// <param name="ActiveInstalls">Currently active installations.</param>
/// <param name="Pricing">Pricing configuration (null if not set).</param>
/// <param name="CategoryNames">List of assigned category names.</param>
/// <param name="Screenshots">Gallery screenshot images.</param>
/// <param name="CreatedAt">UTC creation timestamp.</param>
/// <summary>
/// Represents the AppListingResponse type.
/// </summary>
public record AppListingResponse(
    string Id,
    string PluginId,
    string DeveloperProfileId,
    string DeveloperName,
    string Name,
    string Tagline,
    string Description,
    string IconUrl,
    string Version,
    bool IsPublished,
    bool IsFeatured,
    decimal AverageRating,
    int ReviewCount,
    int TotalInstalls,
    int ActiveInstalls,
    AppPricingResponse? Pricing,
    List<string> CategoryNames,
    List<AppScreenshotResponse> Screenshots,
    DateTime CreatedAt
);

/// <summary>Lightweight list item for storefront browse grids and search results.</summary>
/// <param name="Id">Encrypted listing ID.</param>
/// <param name="Name">App display name.</param>
/// <param name="Tagline">Short tagline for the card.</param>
/// <param name="IconUrl">App icon for the grid thumbnail.</param>
/// <param name="DeveloperName">Developer display name.</param>
/// <param name="AverageRating">Star rating for the badge.</param>
/// <param name="ReviewCount">Review count label.</param>
/// <param name="TotalInstalls">Install count label.</param>
/// <param name="IsPublished">Publication status indicator.</param>
/// <param name="IsFeatured">Featured badge indicator.</param>
/// <param name="PricingModel">Pricing model label (e.g., "Free", "PaidOnce").</param>
/// <param name="Price">Price amount (null for free apps).</param>
/// <param name="CreatedAt">Creation date for sorting.</param>
/// <summary>
/// Represents the AppListingListResponse type.
/// </summary>
public record AppListingListResponse(
    string Id,
    string Name,
    string Tagline,
    string IconUrl,
    string DeveloperName,
    decimal AverageRating,
    int ReviewCount,
    int TotalInstalls,
    bool IsPublished,
    bool IsFeatured,
    string? PricingModel,
    decimal? Price,
    DateTime CreatedAt
);

/// <summary>Input DTO for creating a new app listing.</summary>
/// <param name="PluginId">The Plugin module plugin to list.</param>
/// <param name="DeveloperProfileId">Developer publishing this listing.</param>
/// <param name="Name">App display name.</param>
/// <param name="Tagline">Short marketing tagline (max 300 chars).</param>
/// <param name="Description">Full description (rich text).</param>
/// <param name="IconUrl">Icon image URL.</param>
/// <param name="Version">Initial version string.</param>
/// <param name="CategoryIds">Optional list of category IDs to assign.</param>
/// <summary>
/// Represents the CreateAppListingRequest type.
/// </summary>
public record CreateAppListingRequest(
    string PluginId,
    string DeveloperProfileId,
    string Name,
    string Tagline,
    string Description,
    string IconUrl,
    string Version,
    List<string>? CategoryIds
);

/// <summary>Input DTO for updating an existing app listing.</summary>
/// <param name="Name">Updated display name.</param>
/// <param name="Tagline">Updated tagline.</param>
/// <param name="Description">Updated description.</param>
/// <param name="IconUrl">Updated icon URL.</param>
/// <param name="Version">Updated version string.</param>
/// <summary>
/// Represents the UpdateAppListingRequest type.
/// </summary>
public record UpdateAppListingRequest(
    string Name,
    string Tagline,
    string Description,
    string IconUrl,
    string Version
)
{ public byte[]? RowVersion { get; set; } }

// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
//  APP PRICING DTOs
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

/// <summary>Response DTO for app pricing configuration.</summary>
/// <param name="Id">Encrypted pricing ID.</param>
/// <param name="Model">Pricing model type.</param>
/// <param name="Price">Base price amount.</param>
/// <param name="Currency">ISO 4217 currency code.</param>
/// <param name="TrialDays">Free trial period in days.</param>
/// <summary>
/// Represents the AppPricingResponse type.
/// </summary>
public record AppPricingResponse(
    string Id,
    PricingModel Model,
    decimal Price,
    string Currency,
    int TrialDays
);

/// <summary>Input DTO for setting or updating an app's pricing.</summary>
/// <param name="AppListingId">The listing to set pricing for.</param>
/// <param name="Model">Desired pricing model.</param>
/// <param name="Price">Base price (0 for free).</param>
/// <param name="Currency">ISO 4217 currency code.</param>
/// <param name="TrialDays">Trial period in days (0 = no trial).</param>
/// <summary>
/// Represents the SetAppPricingRequest type.
/// </summary>
public record SetAppPricingRequest(
    string AppListingId,
    PricingModel Model,
    decimal Price,
    string Currency,
    int TrialDays
);

// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
//  APP SCREENSHOT DTOs
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

/// <summary>Response DTO for an app screenshot in the listing detail gallery.</summary>
/// <param name="Id">Encrypted screenshot ID.</param>
/// <param name="ImageUrl">URL to the screenshot image file.</param>
/// <param name="Caption">Alt-text / caption for the image.</param>
/// <param name="SortOrder">Display order in the carousel.</param>
/// <summary>
/// Represents the AppScreenshotResponse type.
/// </summary>
public record AppScreenshotResponse(
    string Id,
    string ImageUrl,
    string Caption,
    int SortOrder
);

// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
//  APP CATEGORY DTOs
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

/// <summary>Response DTO for a marketplace category with aggregate app count.</summary>
/// <param name="Id">Encrypted category ID.</param>
/// <param name="NameEn">Category name in English.</param>
/// <param name="NameAr">Category name in Arabic.</param>
/// <param name="Slug">URL-safe routing slug.</param>
/// <param name="Icon">Icon identifier for the category badge.</param>
/// <param name="Description">Category description text.</param>
/// <param name="SortOrder">Display order in navigation.</param>
/// <param name="AppCount">Number of app listings in this category.</param>
/// <summary>
/// Represents the AppCategoryResponse type.
/// </summary>
public record AppCategoryResponse(
    string Id,
    string NameEn,
    string NameAr,
    string Slug,
    string Icon,
    string Description,
    int SortOrder,
    int AppCount
);

/// <summary>Input DTO for creating a new marketplace category.</summary>
/// <param name="NameEn">English name.</param>
/// <param name="NameAr">Arabic name.</param>
/// <param name="Slug">URL-safe slug (must be unique).</param>
/// <param name="Icon">Icon identifier.</param>
/// <param name="Description">Category description.</param>
/// <param name="SortOrder">Display order (lower = first).</param>
/// <summary>
/// Represents the CreateAppCategoryRequest type.
/// </summary>
public record CreateAppCategoryRequest(
    string NameEn,
    string NameAr,
    string Slug,
    string Icon,
    string Description,
    int SortOrder
);

/// <summary>Input DTO for updating an existing marketplace category.</summary>
/// <param name="NameEn">Updated English name.</param>
/// <param name="NameAr">Updated Arabic name.</param>
/// <param name="Slug">Updated URL slug.</param>
/// <param name="Icon">Updated icon identifier.</param>
/// <param name="Description">Updated description.</param>
/// <param name="SortOrder">Updated sort order.</param>
/// <summary>
/// Represents the UpdateAppCategoryRequest type.
/// </summary>
public record UpdateAppCategoryRequest(
    string NameEn,
    string NameAr,
    string Slug,
    string Icon,
    string Description,
    int SortOrder
)
{ public byte[]? RowVersion { get; set; } }

// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
//  APP SUBMISSION DTOs
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

/// <summary>Response DTO for an app submission with review details.</summary>
/// <param name="Id">Encrypted submission ID.</param>
/// <param name="AppListingId">The listing this submission is for.</param>
/// <param name="AppName">Listing name (denormalized for display).</param>
/// <param name="PluginVersionId">Plugin version being submitted.</param>
/// <param name="Status">Current review pipeline status.</param>
/// <param name="SubmittedAt">When the developer submitted.</param>
/// <param name="ReviewedAt">When review was completed (null if pending).</param>
/// <param name="ReviewFeedback">Reviewer's feedback message.</param>
/// <param name="CreatedAt">Entity creation timestamp.</param>
/// <summary>
/// Represents the AppSubmissionResponse type.
/// </summary>
public record AppSubmissionResponse(
    string Id,
    string AppListingId,
    string AppName,
    string PluginVersionId,
    SubmissionStatus Status,
    DateTime SubmittedAt,
    DateTime? ReviewedAt,
    string? ReviewFeedback,
    DateTime CreatedAt
);

/// <summary>Input DTO for creating a new app submission for review.</summary>
/// <param name="AppListingId">The listing to submit.</param>
/// <param name="PluginVersionId">The specific plugin version to review.</param>
/// <summary>
/// Represents the CreateAppSubmissionRequest type.
/// </summary>
public record CreateAppSubmissionRequest(
    string AppListingId,
    string PluginVersionId,
    string? ManifestJson = null
);

// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
//  APP REVIEW DTOs
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

/// <summary>Full detail response for a user review (includes reply if present).</summary>
/// <param name="Id">Encrypted review ID.</param>
/// <param name="AppListingId">The listing being reviewed.</param>
/// <param name="TenantId">Tenant of the reviewing user.</param>
/// <param name="UserId">User who wrote the review.</param>
/// <param name="Rating">Star rating (1â€“5).</param>
/// <param name="Title">Review headline.</param>
/// <param name="Content">Review body text.</param>
/// <param name="Reply">Developer's reply (null if no reply yet).</param>
/// <param name="CreatedAt">When the review was posted.</param>
/// <summary>
/// Represents the AppReviewResponse type.
/// </summary>
public record AppReviewResponse(
    string Id,
    string AppListingId,
    string TenantId,
    string UserId,
    int Rating,
    string Title,
    string Content,
    AppReviewReplyResponse? Reply,
    DateTime CreatedAt
);

/// <summary>Lightweight review list item for admin moderation grids.</summary>
/// <param name="Id">Encrypted review ID.</param>
/// <param name="AppListingId">The listing this review is for.</param>
/// <param name="AppName">App name (denormalized for display).</param>
/// <param name="Rating">Star rating.</param>
/// <param name="Title">Review headline.</param>
/// <param name="Content">Review body text.</param>
/// <param name="HasReply">Whether the developer has replied.</param>
/// <param name="CreatedAt">Posted date.</param>
/// <summary>
/// Represents the AppReviewListResponse type.
/// </summary>
public record AppReviewListResponse(
    string Id,
    string AppListingId,
    string AppName,
    int Rating,
    string Title,
    string Content,
    bool HasReply,
    DateTime CreatedAt
);

/// <summary>Input DTO for submitting a new app review.</summary>
/// <param name="AppListingId">The listing to review.</param>
/// <param name="TenantId">Tenant of the reviewing user.</param>
/// <param name="UserId">User submitting the review.</param>
/// <param name="Rating">Star rating (1â€“5).</param>
/// <param name="Title">Review headline.</param>
/// <param name="Content">Review body text.</param>
/// <summary>
/// Represents the CreateAppReviewRequest type.
/// </summary>
public record CreateAppReviewRequest(
    string AppListingId,
    string TenantId,
    string UserId,
    int Rating,
    string Title,
    string Content
);

/// <summary>Response DTO for a developer's reply to a user review.</summary>
/// <param name="Id">Encrypted reply ID.</param>
/// <param name="Content">Reply text content.</param>
/// <param name="CreatedAt">When the reply was posted.</param>
/// <summary>
/// Represents the AppReviewReplyResponse type.
/// </summary>
public record AppReviewReplyResponse(
    string Id,
    string Content,
    DateTime CreatedAt
);

// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
//  APP PURCHASE DTOs
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

/// <summary>Response DTO for an app purchase record.</summary>
/// <param name="Id">Encrypted purchase ID.</param>
/// <param name="AppListingId">The purchased listing.</param>
/// <param name="AppName">App name (denormalized for display).</param>
/// <param name="TenantId">Purchasing tenant.</param>
/// <param name="PurchaseDate">Transaction completion date.</param>
/// <param name="AmountPaid">Amount charged.</param>
/// <param name="Currency">ISO 4217 currency code.</param>
/// <param name="Status">Payment status.</param>
/// <param name="CreatedAt">Record creation timestamp.</param>
/// <summary>
/// Represents the AppPurchaseResponse type.
/// </summary>
public record AppPurchaseResponse(
    string Id,
    string AppListingId,
    string AppName,
    string TenantId,
    DateTime PurchaseDate,
    decimal AmountPaid,
    string Currency,
    string Status,
    DateTime CreatedAt
);

/// <summary>Input DTO for initiating an app purchase.</summary>
/// <param name="AppListingId">The listing to purchase.</param>
/// <param name="TenantId">The tenant making the purchase.</param>
/// <summary>
/// Represents the CreateAppPurchaseRequest type.
/// </summary>
public record CreateAppPurchaseRequest(
    string AppListingId,
    string TenantId
);

// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
//  DEVELOPER PAYOUT DTOs
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

/// <summary>Full detail response for a developer payout record.</summary>
/// <param name="Id">Encrypted payout ID.</param>
/// <param name="DeveloperProfileId">Developer receiving the payout.</param>
/// <param name="DeveloperName">Developer display name.</param>
/// <param name="Amount">Payout amount after commission.</param>
/// <param name="Currency">ISO 4217 currency code.</param>
/// <param name="PeriodStart">Payout period start date.</param>
/// <param name="PeriodEnd">Payout period end date.</param>
/// <param name="Status">Current payout status.</param>
/// <param name="StripeTransferId">Stripe transfer ID for reconciliation.</param>
/// <param name="CreatedAt">Record creation timestamp.</param>
/// <summary>
/// Represents the DeveloperPayoutResponse type.
/// </summary>
public record DeveloperPayoutResponse(
    string Id,
    string DeveloperProfileId,
    string DeveloperName,
    decimal Amount,
    string Currency,
    DateTime PeriodStart,
    DateTime PeriodEnd,
    PayoutStatus Status,
    string StripeTransferId,
    DateTime CreatedAt
);

/// <summary>Lightweight payout list item for the developer dashboard.</summary>
/// <param name="Id">Encrypted payout ID.</param>
/// <param name="DeveloperName">Developer display name.</param>
/// <param name="Amount">Payout amount.</param>
/// <param name="Currency">Currency code.</param>
/// <param name="Status">Current status.</param>
/// <param name="PeriodStart">Period start date.</param>
/// <param name="PeriodEnd">Period end date.</param>
/// <param name="CreatedAt">Record creation timestamp.</param>
/// <summary>
/// Represents the DeveloperPayoutListResponse type.
/// </summary>
public record DeveloperPayoutListResponse(
    string Id,
    string DeveloperName,
    decimal Amount,
    string Currency,
    PayoutStatus Status,
    DateTime PeriodStart,
    DateTime PeriodEnd,
    DateTime CreatedAt
);

// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
//  PAYOUT PROCESS REQUEST
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

/// <summary>
/// Request body for triggering a payout transfer.
/// </summary>
/// <param name="ExternalReference">
/// Optional external payment system reference (Stripe Transfer ID, bank transfer number, etc.)
/// for reconciliation purposes. May be null for manual cash settlements.
/// </param>
/// <summary>
/// Represents the ProcessPayoutRequest type.
/// </summary>
public record ProcessPayoutRequest(string? ExternalReference);

// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
//  H-05: INLINE REQUEST DTOs MOVED FROM CONTROLLERS
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

/// <summary>
/// Request body for submission review actions (approve/reject/request revisions).
/// </summary>
/// <param name="Feedback">Reviewer feedback text. May be empty for approvals.</param>
/// <summary>
/// Represents the ReviewSubmissionRequest type.
/// </summary>
public record ReviewSubmissionRequest(string Feedback);
