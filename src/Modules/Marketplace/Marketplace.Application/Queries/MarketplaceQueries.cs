using Core.Application.Abstractions;
using Marketplace.Application.DTOs;
using Marketplace.Domain.Enums;

namespace Marketplace.Application.Queries;

// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
//  DEVELOPER PROFILE QUERIES
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

/// <summary>Retrieves a single developer profile by its ID.</summary>
/// <summary>
/// Represents the GetDeveloperProfileByIdQuery type.
/// </summary>
public sealed record GetDeveloperProfileByIdQuery(Guid Id)
    : IQuery<Result<DeveloperProfileResponse>>;

/// <summary>Retrieves a paginated list of developer profiles with optional search filter.</summary>
/// <summary>
/// Represents the GetDeveloperProfilesQuery type.
/// </summary>
public sealed record GetDeveloperProfilesQuery(int Page, int PageSize, string? Search)
    : IQuery<Result<PagedResult<DeveloperProfileListResponse>>>;

/// <summary>Retrieves a developer profile by the owning tenant ID.</summary>
/// <summary>
/// Represents the GetDeveloperProfileByTenantQuery type.
/// </summary>
public sealed record GetDeveloperProfileByTenantQuery(Guid TenantId)
    : IQuery<Result<DeveloperProfileResponse>>;

// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
//  APP LISTING QUERIES
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

/// <summary>Retrieves a single app listing with full details (pricing, screenshots, categories).</summary>
/// <summary>
/// Represents the GetAppListingByIdQuery type.
/// </summary>
public sealed record GetAppListingByIdQuery(Guid Id) : IQuery<Result<AppListingResponse>>;

/// <summary>Retrieves a paginated list of app listings with search, category, publication, and pricing filters.</summary>
/// <summary>
/// Represents the GetAppListingsQuery type.
/// </summary>
public sealed record GetAppListingsQuery(
    int Page,
    int PageSize,
    string? Search,
    Guid? CategoryId,
    bool? PublishedOnly,
    PricingModel? PricingModel,
    string? SortBy
) : IQuery<Result<PagedResult<AppListingListResponse>>>;

/// <summary>Retrieves featured/promoted app listings for the storefront hero section.</summary>
/// <summary>
/// Represents the GetFeaturedListingsQuery type.
/// </summary>
public sealed record GetFeaturedListingsQuery(int Limit)
    : IQuery<Result<List<AppListingListResponse>>>;

// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
//  APP CATEGORY QUERIES
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

/// <summary>Retrieves all marketplace categories with aggregate app counts, ordered by SortOrder.</summary>
/// <summary>
/// Represents the GetAppCategoriesQuery type.
/// </summary>
public sealed record GetAppCategoriesQuery() : IQuery<Result<List<AppCategoryResponse>>>;

/// <summary>Retrieves a single marketplace category by ID.</summary>
/// <summary>
/// Represents the GetAppCategoryByIdQuery type.
/// </summary>
public sealed record GetAppCategoryByIdQuery(Guid Id) : IQuery<Result<AppCategoryResponse>>;

// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
//  APP SUBMISSION QUERIES
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

/// <summary>Retrieves a paginated list of app submissions, optionally filtered by review status.</summary>
/// <summary>
/// Represents the GetAppSubmissionsQuery type.
/// </summary>
public sealed record GetAppSubmissionsQuery(int Page, int PageSize, SubmissionStatus? Status)
    : IQuery<Result<PagedResult<AppSubmissionResponse>>>;

/// <summary>Retrieves a single app submission with review task details.</summary>
/// <summary>
/// Represents the GetAppSubmissionByIdQuery type.
/// </summary>
public sealed record GetAppSubmissionByIdQuery(Guid Id) : IQuery<Result<AppSubmissionResponse>>;

// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
//  APP REVIEW QUERIES
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

/// <summary>Retrieves a paginated list of user reviews for a specific app listing.</summary>
/// <summary>
/// Represents the GetAppReviewsQuery type.
/// </summary>
public sealed record GetAppReviewsQuery(Guid AppListingId, int Page, int PageSize)
    : IQuery<Result<PagedResult<AppReviewListResponse>>>;

// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
//  APP PURCHASE QUERIES
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

/// <summary>Retrieves a paginated list of app purchases, optionally filtered by tenant.</summary>
/// <summary>
/// Represents the GetAppPurchasesQuery type.
/// </summary>
public sealed record GetAppPurchasesQuery(int Page, int PageSize, Guid? TenantId)
    : IQuery<Result<PagedResult<AppPurchaseResponse>>>,
        IRequireFeature
{
    /// <inheritdoc />
    public string RequiredFeatureName => "Marketplace.Enabled";
}

// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
//  DEVELOPER PAYOUT QUERIES
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

/// <summary>Retrieves a paginated list of developer payouts for a specific developer profile.</summary>
/// <summary>
/// Represents the GetDeveloperPayoutsQuery type.
/// </summary>
public sealed record GetDeveloperPayoutsQuery(Guid DeveloperProfileId, int Page, int PageSize)
    : IQuery<Result<PagedResult<DeveloperPayoutListResponse>>>,
        IRequireFeature
{
    /// <inheritdoc />
    public string RequiredFeatureName => "Marketplace.Enabled";
}
