using Marketplace.Application.DTOs;

namespace Marketplace.Application.Queries;

// ═══════════════════════════════════════════════════════════════
//  DEVELOPER PROFILE QUERIES
// ═══════════════════════════════════════════════════════════════

/// <summary>Retrieves a single developer profile by its ID.</summary>
public record GetDeveloperProfileByIdQuery(Guid Id)
    : IRequest<Result<DeveloperProfileResponse>>;

/// <summary>Retrieves a paginated list of developer profiles with optional search filter.</summary>
public record GetDeveloperProfilesQuery(int Page, int PageSize, string? Search)
    : IRequest<Result<PagedResult<DeveloperProfileListResponse>>>;

/// <summary>Retrieves a developer profile by the owning tenant ID.</summary>
public record GetDeveloperProfileByTenantQuery(Guid TenantId)
    : IRequest<Result<DeveloperProfileResponse>>;

// ═══════════════════════════════════════════════════════════════
//  APP LISTING QUERIES
// ═══════════════════════════════════════════════════════════════

/// <summary>Retrieves a single app listing with full details (pricing, screenshots, categories).</summary>
public record GetAppListingByIdQuery(Guid Id)
    : IRequest<Result<AppListingResponse>>;

/// <summary>Retrieves a paginated list of app listings with search, category, and publication filters.</summary>
public record GetAppListingsQuery(int Page, int PageSize, string? Search, Guid? CategoryId, bool? PublishedOnly)
    : IRequest<Result<PagedResult<AppListingListResponse>>>;

/// <summary>Retrieves featured/promoted app listings for the storefront hero section.</summary>
public record GetFeaturedListingsQuery(int Limit)
    : IRequest<Result<List<AppListingListResponse>>>;

// ═══════════════════════════════════════════════════════════════
//  APP CATEGORY QUERIES
// ═══════════════════════════════════════════════════════════════

/// <summary>Retrieves all marketplace categories with aggregate app counts, ordered by SortOrder.</summary>
public record GetAppCategoriesQuery()
    : IRequest<Result<List<AppCategoryResponse>>>;

/// <summary>Retrieves a single marketplace category by ID.</summary>
public record GetAppCategoryByIdQuery(Guid Id)
    : IRequest<Result<AppCategoryResponse>>;

// ═══════════════════════════════════════════════════════════════
//  APP SUBMISSION QUERIES
// ═══════════════════════════════════════════════════════════════

/// <summary>Retrieves a paginated list of app submissions, optionally filtered by review status.</summary>
public record GetAppSubmissionsQuery(int Page, int PageSize, SubmissionStatus? Status)
    : IRequest<Result<PagedResult<AppSubmissionResponse>>>;

/// <summary>Retrieves a single app submission with review task details.</summary>
public record GetAppSubmissionByIdQuery(Guid Id)
    : IRequest<Result<AppSubmissionResponse>>;

// ═══════════════════════════════════════════════════════════════
//  APP REVIEW QUERIES
// ═══════════════════════════════════════════════════════════════

/// <summary>Retrieves a paginated list of user reviews for a specific app listing.</summary>
public record GetAppReviewsQuery(Guid AppListingId, int Page, int PageSize)
    : IRequest<Result<PagedResult<AppReviewListResponse>>>;

// ═══════════════════════════════════════════════════════════════
//  APP PURCHASE QUERIES
// ═══════════════════════════════════════════════════════════════

/// <summary>Retrieves a paginated list of app purchases, optionally filtered by tenant.</summary>
public record GetAppPurchasesQuery(int Page, int PageSize, Guid? TenantId)
    : IRequest<Result<PagedResult<AppPurchaseResponse>>>;

// ═══════════════════════════════════════════════════════════════
//  DEVELOPER PAYOUT QUERIES
// ═══════════════════════════════════════════════════════════════

/// <summary>Retrieves a paginated list of developer payouts for a specific developer profile.</summary>
public record GetDeveloperPayoutsQuery(Guid DeveloperProfileId, int Page, int PageSize)
    : IRequest<Result<PagedResult<DeveloperPayoutListResponse>>>;
