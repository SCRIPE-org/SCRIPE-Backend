using Marketplace.Application.DTOs;
using Marketplace.Domain.Enums;

namespace Marketplace.Application.Queries;

// ═══════════════════════════════════════════════════════════════
//  DEVELOPER PROFILE QUERIES
// ═══════════════════════════════════════════════════════════════

/// <summary>Retrieves a single developer profile by its ID.</summary>
public sealed record GetDeveloperProfileByIdQuery(Guid Id)
    : IQuery<Result<DeveloperProfileResponse>>;

/// <summary>Retrieves a paginated list of developer profiles with optional search filter.</summary>
public sealed record GetDeveloperProfilesQuery(int Page, int PageSize, string? Search)
    : IQuery<Result<PagedResult<DeveloperProfileListResponse>>>;

/// <summary>Retrieves a developer profile by the owning tenant ID.</summary>
public sealed record GetDeveloperProfileByTenantQuery(Guid TenantId)
    : IQuery<Result<DeveloperProfileResponse>>;

// ═══════════════════════════════════════════════════════════════
//  APP LISTING QUERIES
// ═══════════════════════════════════════════════════════════════

/// <summary>Retrieves a single app listing with full details (pricing, screenshots, categories).</summary>
public sealed record GetAppListingByIdQuery(Guid Id)
    : IQuery<Result<AppListingResponse>>;

/// <summary>Retrieves a paginated list of app listings with search, category, publication, and pricing filters.</summary>
public sealed record GetAppListingsQuery(
    int Page, int PageSize, string? Search, Guid? CategoryId, bool? PublishedOnly,
    PricingModel? PricingModel, string? SortBy)
    : IQuery<Result<PagedResult<AppListingListResponse>>>;

/// <summary>Retrieves featured/promoted app listings for the storefront hero section.</summary>
public sealed record GetFeaturedListingsQuery(int Limit)
    : IQuery<Result<List<AppListingListResponse>>>;

// ═══════════════════════════════════════════════════════════════
//  APP CATEGORY QUERIES
// ═══════════════════════════════════════════════════════════════

/// <summary>Retrieves all marketplace categories with aggregate app counts, ordered by SortOrder.</summary>
public sealed record GetAppCategoriesQuery()
    : IQuery<Result<List<AppCategoryResponse>>>;

/// <summary>Retrieves a single marketplace category by ID.</summary>
public sealed record GetAppCategoryByIdQuery(Guid Id)
    : IQuery<Result<AppCategoryResponse>>;

// ═══════════════════════════════════════════════════════════════
//  APP SUBMISSION QUERIES
// ═══════════════════════════════════════════════════════════════

/// <summary>Retrieves a paginated list of app submissions, optionally filtered by review status.</summary>
public sealed record GetAppSubmissionsQuery(int Page, int PageSize, SubmissionStatus? Status)
    : IQuery<Result<PagedResult<AppSubmissionResponse>>>;

/// <summary>Retrieves a single app submission with review task details.</summary>
public sealed record GetAppSubmissionByIdQuery(Guid Id)
    : IQuery<Result<AppSubmissionResponse>>;

// ═══════════════════════════════════════════════════════════════
//  APP REVIEW QUERIES
// ═══════════════════════════════════════════════════════════════

/// <summary>Retrieves a paginated list of user reviews for a specific app listing.</summary>
public sealed record GetAppReviewsQuery(Guid AppListingId, int Page, int PageSize)
    : IQuery<Result<PagedResult<AppReviewListResponse>>>;

// ═══════════════════════════════════════════════════════════════
//  APP PURCHASE QUERIES
// ═══════════════════════════════════════════════════════════════

/// <summary>Retrieves a paginated list of app purchases, optionally filtered by tenant.</summary>
public sealed record GetAppPurchasesQuery(int Page, int PageSize, Guid? TenantId)
    : IQuery<Result<PagedResult<AppPurchaseResponse>>>;

// ═══════════════════════════════════════════════════════════════
//  DEVELOPER PAYOUT QUERIES
// ═══════════════════════════════════════════════════════════════

/// <summary>Retrieves a paginated list of developer payouts for a specific developer profile.</summary>
public sealed record GetDeveloperPayoutsQuery(Guid DeveloperProfileId, int Page, int PageSize)
    : IQuery<Result<PagedResult<DeveloperPayoutListResponse>>>;
