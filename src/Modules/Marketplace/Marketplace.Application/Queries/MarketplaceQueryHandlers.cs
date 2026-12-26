// FILE-EXCEPTION: file length
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Marketplace.Application.DTOs;
using Marketplace.Application.Services;
using Marketplace.Domain.Entities;
using Marketplace.Domain.Interfaces;

namespace Marketplace.Application.Queries;

// ═══════════════════════════════════════════════════════════════
//  DEVELOPER PROFILE QUERY HANDLERS
// ═══════════════════════════════════════════════════════════════

/// <summary>
/// Handles retrieval of a single developer profile by ID.
/// Maps the domain entity to a full-detail response DTO.
/// </summary>
public sealed class GetDeveloperProfileByIdQueryHandler(
    IDeveloperProfileRepository repo,
    IIdEncryptionService idEncryption,
    ICurrentUser currentUser
) : IRequestHandler<GetDeveloperProfileByIdQuery, Result<DeveloperProfileResponse>>
{
    /// <summary>Loads the profile by ID with tenant isolation (D4 NotFound) and gated StripeConnectAccountId projection.</summary>
    public async Task<Result<DeveloperProfileResponse>> Handle(
        GetDeveloperProfileByIdQuery request,
        CancellationToken ct
    )
    {
        var profile = await repo.GetByIdAsync(request.Id, ct);
        if (
            profile is null
            || !MarketplaceTenantScope.CanAccessTenant(currentUser, profile.TenantId)
        )
            return Result.Failure<DeveloperProfileResponse>(
                Error.NotFound("Developer profile not found")
            );

        return Result.Success(MapToResponse(profile));
    }

    /// <summary>Maps a DeveloperProfile entity to its full response DTO.</summary>
    private DeveloperProfileResponse MapToResponse(DeveloperProfile p) =>
        new(
            idEncryption.Encrypt(p.Id),
            idEncryption.Encrypt(p.TenantId),
            p.DeveloperName,
            p.Website,
            p.SupportEmail,
            p.Bio,
            p.IsVerified,
            MarketplaceTenantScope.ProjectStripeConnectAccountId(p, currentUser),
            p.AppListings?.Count ?? 0,
            p.CreatedAt
        );
}

/// <summary>
/// Handles paginated retrieval of developer profiles with optional text search.
/// Returns lightweight list response DTOs.
/// </summary>
public sealed class GetDeveloperProfilesQueryHandler(
    IDeveloperProfileRepository repo,
    IIdEncryptionService idEncryption,
    ICurrentUser currentUser
) : IRequestHandler<GetDeveloperProfilesQuery, Result<PagedResult<DeveloperProfileListResponse>>>
{
    /// <summary>Fetches a page of developer profiles with strict tenant scoping.</summary>
    public async Task<Result<PagedResult<DeveloperProfileListResponse>>> Handle(
        GetDeveloperProfilesQuery request,
        CancellationToken ct
    )
    {
        var callerTenantId = MarketplaceTenantScope.ResolveCallerTenantId(currentUser);
        if (!callerTenantId.HasValue && !currentUser.IsSystemProtectedAdmin)
            return Result.Failure<PagedResult<DeveloperProfileListResponse>>(
                Error.Forbidden(
                    "Marketplace.TenantContextRequired",
                    "A valid tenant context or platform administrator role is required to view developer profiles."
                )
            );

        var (profiles, total) = await repo.GetPagedAsync(
            request.Page,
            request.PageSize,
            request.Search,
            ct,
            callerTenantId
        );
        var items = profiles
            .Select(p => new DeveloperProfileListResponse(
                idEncryption.Encrypt(p.Id),
                p.DeveloperName,
                p.SupportEmail,
                p.IsVerified,
                p.AppListings?.Count ?? 0,
                p.CreatedAt
            ))
            .ToList();
        return Result.Success(
            new PagedResult<DeveloperProfileListResponse>(
                items,
                total,
                request.Page,
                request.PageSize
            )
        );
    }
}

/// <summary>
/// Handles retrieval of a developer profile by the owning tenant ID.
/// Used by the "My Developer Profile" endpoint.
/// </summary>
public sealed class GetDeveloperProfileByTenantQueryHandler(
    IDeveloperProfileRepository repo,
    IIdEncryptionService idEncryption,
    ICurrentUser currentUser
) : IRequestHandler<GetDeveloperProfileByTenantQuery, Result<DeveloperProfileResponse>>
{
    /// <summary>Looks up the developer profile for the specified tenant with D4 NotFound isolation.</summary>
    public async Task<Result<DeveloperProfileResponse>> Handle(
        GetDeveloperProfileByTenantQuery request,
        CancellationToken ct
    )
    {
        if (!MarketplaceTenantScope.CanAccessTenant(currentUser, request.TenantId))
            return Result.Failure<DeveloperProfileResponse>(
                Error.NotFound("Developer profile not found for this tenant")
            );

        var profile = await repo.GetByTenantIdAsync(request.TenantId, ct);
        if (profile is null)
            return Result.Failure<DeveloperProfileResponse>(
                Error.NotFound("Developer profile not found for this tenant")
            );

        return Result.Success(
            new DeveloperProfileResponse(
                idEncryption.Encrypt(profile.Id),
                idEncryption.Encrypt(profile.TenantId),
                profile.DeveloperName,
                profile.Website,
                profile.SupportEmail,
                profile.Bio,
                profile.IsVerified,
                MarketplaceTenantScope.ProjectStripeConnectAccountId(profile, currentUser),
                profile.AppListings?.Count ?? 0,
                profile.CreatedAt
            )
        );
    }
}

// ═══════════════════════════════════════════════════════════════
//  APP LISTING QUERY HANDLERS
// ═══════════════════════════════════════════════════════════════

/// <summary>
/// Handles retrieval of a single app listing with all related data
/// (pricing, screenshots, categories, developer info).
/// </summary>
public sealed class GetAppListingByIdQueryHandler(
    IAppListingRepository repo,
    IIdEncryptionService idEncryption
) : IRequestHandler<GetAppListingByIdQuery, Result<AppListingResponse>>
{
    /// <summary>Loads the listing with eager-loaded relationships and maps to full DTO.</summary>
    public async Task<Result<AppListingResponse>> Handle(
        GetAppListingByIdQuery request,
        CancellationToken ct
    )
    {
        var listing = await repo.GetByIdWithDetailsAsync(request.Id, ct);
        if (listing is null)
            return Result.Failure<AppListingResponse>(Error.NotFound("App listing not found"));

        var pricing = listing.Pricing is not null
            ? new AppPricingResponse(
                idEncryption.Encrypt(listing.Pricing.Id),
                listing.Pricing.Model,
                listing.Pricing.Price,
                listing.Pricing.Currency,
                listing.Pricing.TrialDays
            )
            : null;

        var screenshots = listing
            .Screenshots?.Select(s => new AppScreenshotResponse(
                idEncryption.Encrypt(s.Id),
                s.ImageUrl,
                s.Caption,
                s.SortOrder
            ))
            .ToList()
            ?? [];
        var categoryNames = listing
            .CategoryMappings?.Select(cm => cm.AppCategory?.NameEn ?? "")
            .Where(n => !string.IsNullOrEmpty(n))
            .ToList()
            ?? [];

        return Result.Success(
            new AppListingResponse(
                idEncryption.Encrypt(listing.Id),
                idEncryption.Encrypt(listing.PluginId),
                idEncryption.Encrypt(listing.DeveloperProfileId),
                listing.DeveloperProfile?.DeveloperName ?? "",
                listing.Name,
                listing.Tagline,
                listing.Description,
                listing.IconUrl,
                listing.Version,
                listing.IsPublished,
                listing.IsFeatured,
                listing.AverageRating,
                listing.ReviewCount,
                listing.TotalInstalls,
                listing.ActiveInstalls,
                pricing,
                categoryNames,
                screenshots,
                listing.CreatedAt
            )
        );
    }
}

/// <summary>
/// Handles paginated retrieval of app listings with optional filtering by
/// search text, category, and publication status.
/// </summary>
public sealed class GetAppListingsQueryHandler(
    IAppListingRepository repo,
    IIdEncryptionService idEncryption
) : IRequestHandler<GetAppListingsQuery, Result<PagedResult<AppListingListResponse>>>
{
    /// <summary>Fetches a page of listings and maps to lightweight list DTOs.</summary>
    public async Task<Result<PagedResult<AppListingListResponse>>> Handle(
        GetAppListingsQuery request,
        CancellationToken ct
    )
    {
        var (listings, total) = await repo.GetPagedAsync(
            request.Page,
            request.PageSize,
            request.Search,
            request.CategoryId,
            request.PublishedOnly,
            request.PricingModel,
            request.SortBy,
            ct
        );
        var items = listings
            .Select(l => new AppListingListResponse(
                idEncryption.Encrypt(l.Id),
                l.Name,
                l.Tagline,
                l.IconUrl,
                l.DeveloperProfile?.DeveloperName ?? "",
                l.AverageRating,
                l.ReviewCount,
                l.TotalInstalls,
                l.IsPublished,
                l.IsFeatured,
                l.Pricing?.Model.ToString(),
                l.Pricing?.Price,
                l.CreatedAt
            ))
            .ToList();
        return Result.Success(
            new PagedResult<AppListingListResponse>(items, total, request.Page, request.PageSize)
        );
    }
}

/// <summary>
/// Handles retrieval of featured/promoted app listings for the storefront hero section.
/// Returns up to the requested limit, sorted by rating.
/// </summary>
public sealed class GetFeaturedListingsQueryHandler(
    IAppListingRepository repo,
    IIdEncryptionService idEncryption
) : IRequestHandler<GetFeaturedListingsQuery, Result<List<AppListingListResponse>>>
{
    /// <summary>Loads featured listings and maps to list DTOs.</summary>
    public async Task<Result<List<AppListingListResponse>>> Handle(
        GetFeaturedListingsQuery request,
        CancellationToken ct
    )
    {
        var listings = await repo.GetFeaturedAsync(request.Limit, ct);
        var items = listings
            .Select(l => new AppListingListResponse(
                idEncryption.Encrypt(l.Id),
                l.Name,
                l.Tagline,
                l.IconUrl,
                l.DeveloperProfile?.DeveloperName ?? "",
                l.AverageRating,
                l.ReviewCount,
                l.TotalInstalls,
                l.IsPublished,
                l.IsFeatured,
                l.Pricing?.Model.ToString(),
                l.Pricing?.Price,
                l.CreatedAt
            ))
            .ToList();
        return Result.Success(items);
    }
}

// ═══════════════════════════════════════════════════════════════
//  APP CATEGORY QUERY HANDLERS
// ═══════════════════════════════════════════════════════════════

/// <summary>
/// Handles retrieval of all marketplace categories with aggregate app counts.
/// Used for sidebar navigation and category browse pages.
/// </summary>
public sealed class GetAppCategoriesQueryHandler(
    IAppCategoryRepository repo,
    IIdEncryptionService idEncryption
) : IRequestHandler<GetAppCategoriesQuery, Result<List<AppCategoryResponse>>>
{
    /// <summary>Loads all categories with computed app counts.</summary>
    public async Task<Result<List<AppCategoryResponse>>> Handle(
        GetAppCategoriesQuery request,
        CancellationToken ct
    )
    {
        var categories = await repo.GetAllWithAppCountAsync(ct);
        var items = categories
            .Select(c => new AppCategoryResponse(
                idEncryption.Encrypt(c.Category.Id),
                c.Category.NameEn,
                c.Category.NameAr,
                c.Category.Slug,
                c.Category.Icon,
                c.Category.Description,
                c.Category.SortOrder,
                c.AppCount
            ))
            .ToList();
        return Result.Success(items);
    }
}

/// <summary>
/// Handles retrieval of a single marketplace category by ID.
/// Computes the app count from the category's mappings.
/// </summary>
public sealed class GetAppCategoryByIdQueryHandler(
    IAppCategoryRepository repo,
    IIdEncryptionService idEncryption
) : IRequestHandler<GetAppCategoryByIdQuery, Result<AppCategoryResponse>>
{
    /// <summary>Loads the category and computes app count from mappings.</summary>
    public async Task<Result<AppCategoryResponse>> Handle(
        GetAppCategoryByIdQuery request,
        CancellationToken ct
    )
    {
        var categoryWithCount = await repo.GetByIdWithAppCountAsync(request.Id, ct);
        if (categoryWithCount is null)
            return Result.Failure<AppCategoryResponse>(Error.NotFound("Category not found"));

        var (category, appCount) = categoryWithCount.Value;
        return Result.Success(
            new AppCategoryResponse(
                idEncryption.Encrypt(category.Id),
                category.NameEn,
                category.NameAr,
                category.Slug,
                category.Icon,
                category.Description,
                category.SortOrder,
                appCount
            )
        );
    }
}

// ═══════════════════════════════════════════════════════════════
//  APP SUBMISSION QUERY HANDLERS
// ═══════════════════════════════════════════════════════════════

/// <summary>
/// Handles paginated retrieval of app submissions for the admin review queue.
/// Optionally filters by submission status (Pending, Approved, Rejected, etc.).
/// </summary>
public sealed class GetAppSubmissionsQueryHandler(
    IAppSubmissionRepository repo,
    IDeveloperProfileRepository devRepo,
    IIdEncryptionService idEncryption,
    ICurrentUser currentUser
) : IRequestHandler<GetAppSubmissionsQuery, Result<PagedResult<AppSubmissionResponse>>>
{
    /// <summary>Fetches paginated submissions scoped to the caller's developer profile (or full queue for platform admin).</summary>
    public async Task<Result<PagedResult<AppSubmissionResponse>>> Handle(
        GetAppSubmissionsQuery request,
        CancellationToken ct
    )
    {
        Guid? developerProfileId = null;
        var callerTenantId = MarketplaceTenantScope.ResolveCallerTenantId(currentUser);
        if (callerTenantId.HasValue)
        {
            var callerProfile = await devRepo.GetByTenantIdAsync(callerTenantId.Value, ct);
            if (callerProfile is null)
                return Result.Success(
                    new PagedResult<AppSubmissionResponse>([], 0, request.Page, request.PageSize)
                );

            developerProfileId = callerProfile.Id;
        }
        else if (!currentUser.IsSystemProtectedAdmin)
        {
            return Result.Failure<PagedResult<AppSubmissionResponse>>(
                Error.Forbidden(
                    "Marketplace.TenantContextRequired",
                    "A valid tenant context or platform administrator role is required to view app submissions."
                )
            );
        }

        var (submissions, total) = await repo.GetPagedAsync(
            request.Page,
            request.PageSize,
            request.Status,
            ct,
            developerProfileId
        );
        var items = submissions
            .Select(s => new AppSubmissionResponse(
                idEncryption.Encrypt(s.Id),
                idEncryption.Encrypt(s.AppListingId),
                s.AppListing?.Name ?? "",
                idEncryption.Encrypt(s.PluginVersionId),
                s.Status,
                s.SubmittedAt,
                s.ReviewedAt,
                s.ReviewTask?.Feedback,
                s.CreatedAt
            ))
            .ToList();
        return Result.Success(
            new PagedResult<AppSubmissionResponse>(items, total, request.Page, request.PageSize)
        );
    }
}

/// <summary>
/// Handles retrieval of a single app submission with eager-loaded review task details.
/// </summary>
public sealed class GetAppSubmissionByIdQueryHandler(
    IAppSubmissionRepository repo,
    IDeveloperProfileRepository devRepo,
    IIdEncryptionService idEncryption,
    ICurrentUser currentUser
) : IRequestHandler<GetAppSubmissionByIdQuery, Result<AppSubmissionResponse>>
{
    /// <summary>Loads the submission with review task and enforces owning-tenant isolation (D4 NotFound).</summary>
    public async Task<Result<AppSubmissionResponse>> Handle(
        GetAppSubmissionByIdQuery request,
        CancellationToken ct
    )
    {
        var s = await repo.GetByIdWithDetailsAsync(request.Id, ct);
        if (s is null)
            return Result.Failure<AppSubmissionResponse>(Error.NotFound("Submission not found"));

        // Avoid joining or querying StrictTenant DeveloperProfile under platform scope
        // (CurrentTenantId == null), where EF tenant filters and DB-RLS intentionally hide it.
        var callerTenantId = MarketplaceTenantScope.ResolveCallerTenantId(currentUser);
        if (!callerTenantId.HasValue)
        {
            if (!currentUser.IsSystemProtectedAdmin)
                return Result.Failure<AppSubmissionResponse>(
                    Error.NotFound("Submission not found")
                );
        }
        else
        {
            var callerProfile = await devRepo.GetByTenantIdAsync(callerTenantId.Value, ct);
            if (
                callerProfile is null
                || s.AppListing is null
                || callerProfile.Id != s.AppListing.DeveloperProfileId
            )
            {
                return Result.Failure<AppSubmissionResponse>(
                    Error.NotFound("Submission not found")
                );
            }
        }

        return Result.Success(
            new AppSubmissionResponse(
                idEncryption.Encrypt(s.Id),
                idEncryption.Encrypt(s.AppListingId),
                s.AppListing?.Name ?? "",
                idEncryption.Encrypt(s.PluginVersionId),
                s.Status,
                s.SubmittedAt,
                s.ReviewedAt,
                s.ReviewTask?.Feedback,
                s.CreatedAt
            )
        );
    }
}

// ═══════════════════════════════════════════════════════════════
//  APP REVIEW QUERY HANDLERS
// ═══════════════════════════════════════════════════════════════

/// <summary>
/// Handles paginated retrieval of user reviews for a specific app listing.
/// Includes reply presence indicator for UI badges.
/// </summary>
public sealed class GetAppReviewsQueryHandler(
    IAppReviewRepository repo,
    IIdEncryptionService idEncryption
) : IRequestHandler<GetAppReviewsQuery, Result<PagedResult<AppReviewListResponse>>>
{
    /// <summary>Fetches paginated reviews for the listing and maps to list DTOs.</summary>
    public async Task<Result<PagedResult<AppReviewListResponse>>> Handle(
        GetAppReviewsQuery request,
        CancellationToken ct
    )
    {
        var (reviews, total) = await repo.GetPagedByListingAsync(
            request.AppListingId,
            request.Page,
            request.PageSize,
            ct
        );
        var items = reviews
            .Select(r => new AppReviewListResponse(
                idEncryption.Encrypt(r.Id),
                idEncryption.Encrypt(r.AppListingId),
                r.AppListing?.Name ?? "",
                r.Rating,
                r.Title,
                r.Content,
                r.Reply is not null,
                r.CreatedAt
            ))
            .ToList();
        return Result.Success(
            new PagedResult<AppReviewListResponse>(items, total, request.Page, request.PageSize)
        );
    }
}

// ═══════════════════════════════════════════════════════════════
//  APP PURCHASE QUERY HANDLERS
// ═══════════════════════════════════════════════════════════════

/// <summary>
/// Handles paginated retrieval of app purchase records.
/// Optionally filters by tenant for "My Purchases" views.
/// </summary>
public sealed class GetAppPurchasesQueryHandler(
    IAppPurchaseRepository repo,
    IIdEncryptionService idEncryption,
    ICurrentUser currentUser
) : IRequestHandler<GetAppPurchasesQuery, Result<PagedResult<AppPurchaseResponse>>>
{
    /// <summary>Fetches paginated purchases with strict tenant isolation.</summary>
    public async Task<Result<PagedResult<AppPurchaseResponse>>> Handle(
        GetAppPurchasesQuery request,
        CancellationToken ct
    )
    {
        Guid? callerTenantId = currentUser.ContextTenantId
            ?? currentUser.EffectiveTenantId
            ?? currentUser.TenantId;

        Guid? scopedTenantId;
        if (callerTenantId.HasValue)
        {
            if (request.TenantId.HasValue && request.TenantId.Value != callerTenantId.Value)
            {
                return Result.Failure<PagedResult<AppPurchaseResponse>>(
                    Error.Forbidden(
                        "Marketplace.CrossTenantPurchaseAccessDenied",
                        "You cannot view app purchases for another tenant."
                    )
                );
            }

            scopedTenantId = callerTenantId.Value;
        }
        else if (currentUser.IsSystemProtectedAdmin)
        {
            scopedTenantId = request.TenantId;
        }
        else
        {
            return Result.Failure<PagedResult<AppPurchaseResponse>>(
                Error.Forbidden(
                    "Marketplace.TenantContextRequired",
                    "A valid tenant context or platform administrator role is required to view app purchases."
                )
            );
        }

        var (purchases, total) = await repo.GetPagedAsync(
            request.Page,
            request.PageSize,
            scopedTenantId,
            ct
        );
        var items = purchases
            .Select(p => new AppPurchaseResponse(
                idEncryption.Encrypt(p.Id),
                idEncryption.Encrypt(p.AppListingId),
                p.AppListing?.Name ?? "",
                idEncryption.Encrypt(p.TenantId),
                p.PurchaseDate,
                p.AmountPaid,
                p.Currency,
                p.Status,
                p.CreatedAt
            ))
            .ToList();
        return Result.Success(
            new PagedResult<AppPurchaseResponse>(items, total, request.Page, request.PageSize)
        );
    }
}

// ═══════════════════════════════════════════════════════════════
//  DEVELOPER PAYOUT QUERY HANDLERS
// ═══════════════════════════════════════════════════════════════

/// <summary>
/// Handles paginated retrieval of developer payouts for the developer earnings dashboard.
/// Scoped to a specific developer profile.
/// </summary>
public sealed class GetDeveloperPayoutsQueryHandler(
    IDeveloperPayoutRepository repo,
    IDeveloperProfileRepository devRepo,
    IIdEncryptionService idEncryption,
    ICurrentUser currentUser
) : IRequestHandler<GetDeveloperPayoutsQuery, Result<PagedResult<DeveloperPayoutListResponse>>>
{
    /// <summary>Fetches paginated payouts for the specified developer after verifying tenant ownership (D4 NotFound).</summary>
    public async Task<Result<PagedResult<DeveloperPayoutListResponse>>> Handle(
        GetDeveloperPayoutsQuery request,
        CancellationToken ct
    )
    {
        var profile = await devRepo.GetByIdAsync(request.DeveloperProfileId, ct);
        if (
            profile is null
            || !MarketplaceTenantScope.CanAccessTenant(currentUser, profile.TenantId)
        )
            return Result.Failure<PagedResult<DeveloperPayoutListResponse>>(
                Error.NotFound("Developer profile not found")
            );

        var (payouts, total) = await repo.GetPagedByDeveloperAsync(
            request.DeveloperProfileId,
            request.Page,
            request.PageSize,
            ct
        );
        var items = payouts
            .Select(p => new DeveloperPayoutListResponse(
                idEncryption.Encrypt(p.Id),
                p.DeveloperProfile?.DeveloperName ?? "",
                p.Amount,
                p.Currency,
                p.Status,
                p.PeriodStart,
                p.PeriodEnd,
                p.CreatedAt
            ))
            .ToList();
        return Result.Success(
            new PagedResult<DeveloperPayoutListResponse>(
                items,
                total,
                request.Page,
                request.PageSize
            )
        );
    }
}
