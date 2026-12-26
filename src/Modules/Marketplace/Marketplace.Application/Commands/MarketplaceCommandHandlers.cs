// FILE-EXCEPTION: file length
using Core.Application.Events;
using Marketplace.Application.Services;
using Marketplace.Domain.Events;

namespace Marketplace.Application.Commands;

// ═══════════════════════════════════════════════════════════════
//  DEVELOPER PROFILE COMMAND HANDLERS
// ═══════════════════════════════════════════════════════════════

/// <summary>
/// Handles registration of a new developer profile for a tenant.
/// Prevents duplicate registrations (one profile per tenant).
/// </summary>
public sealed class RegisterDeveloperProfileCommandHandler(
    IDeveloperProfileRepository repo,
    ICurrentUser currentUser,
    IMarketplaceUnitOfWork uow
) : IRequestHandler<RegisterDeveloperProfileCommand, Result<Guid>>
{
    /// <summary>Validates uniqueness then creates the developer profile.</summary>
    public async Task<Result<Guid>> Handle(
        RegisterDeveloperProfileCommand request,
        CancellationToken ct
    )
    {
        // Security: TenantId must never be trusted from the request body -- always derive it
        // from the caller's authenticated session. A client-supplied TenantId would let any
        // caller register/impersonate a developer profile under another tenant's identity, and
        // could permanently block that victim tenant's own later registration (their genuine
        // attempt would find the spoofed row and be rejected below as a duplicate).
        if (!currentUser.TenantId.HasValue)
            return Result.Failure<Guid>(
                Error.Forbidden("A tenant context is required to register a developer profile.")
            );

        var tenantId = currentUser.TenantId.Value;

        var existing = await repo.GetByTenantIdAsync(tenantId, ct);
        if (existing is not null)
            return Result.Failure<Guid>(
                Error.Conflict("A developer profile already exists for this tenant")
            );

        var profile = new DeveloperProfile
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            DeveloperName = request.DeveloperName,
            Website = request.Website,
            SupportEmail = request.SupportEmail,
            Bio = request.Bio,
            IsVerified = false,
            StripeConnectAccountId = string.Empty,
        };

        await repo.AddAsync(profile, ct);
        await uow.SaveChangesAsync(ct);
        return Result.Success(profile.Id);
    }
}

/// <summary>
/// Handles updating an existing developer profile's public metadata.
/// </summary>
public sealed class UpdateDeveloperProfileCommandHandler(
    IDeveloperProfileRepository repo,
    ICurrentUser currentUser,
    IMarketplaceUnitOfWork uow
) : IRequestHandler<UpdateDeveloperProfileCommand, Result<bool>>
{
    /// <summary>Loads the profile by ID, verifies tenant ownership (D4 NotFound), applies field updates, and persists.</summary>
    public async Task<Result<bool>> Handle(
        UpdateDeveloperProfileCommand request,
        CancellationToken ct
    )
    {
        var profile = await repo.GetByIdAsync(request.Id, ct);
        if (profile is null)
            return Result.Failure<bool>(Error.NotFound("Developer profile not found"));

        var callerTenantId = MarketplaceTenantScope.ResolveCallerTenantId(currentUser);
        if (!callerTenantId.HasValue || profile.TenantId != callerTenantId.Value)
            return Result.Failure<bool>(Error.NotFound("Developer profile not found"));

        profile.DeveloperName = request.DeveloperName;
        profile.Website = request.Website;
        profile.SupportEmail = request.SupportEmail;
        profile.Bio = request.Bio;

        repo.Update(profile);
        await uow.SaveChangesAsync(ct);
        return Result.Success(true);
    }
}

/// <summary>
/// Admin-only handler that marks a developer profile as verified.
/// Prevents redundant verification attempts.
/// </summary>
public sealed class VerifyDeveloperCommandHandler(
    IDeveloperProfileRepository repo,
    ICurrentUser currentUser,
    IMarketplaceUnitOfWork uow
) : IRequestHandler<VerifyDeveloperCommand, Result<bool>>
{
    /// <summary>Sets IsVerified = true if caller is a platform-protected admin and profile is not yet verified.</summary>
    public async Task<Result<bool>> Handle(VerifyDeveloperCommand request, CancellationToken ct)
    {
        if (!currentUser.IsSystemProtectedAdmin)
            return Result.Failure<bool>(
                Error.Forbidden(
                    "Marketplace.PlatformAdminRequired",
                    "Only platform administrators can verify developer profiles."
                )
            );

        var profile = await repo.GetByIdAsync(request.Id, ct);
        if (profile is null)
            return Result.Failure<bool>(Error.NotFound("Developer profile not found"));

        if (profile.IsVerified)
            return Result.Failure<bool>(Error.Validation("Developer is already verified"));

        profile.IsVerified = true;
        repo.Update(profile);
        await uow.SaveChangesAsync(ct);
        return Result.Success(true);
    }
}

// ═══════════════════════════════════════════════════════════════
//  APP LISTING COMMAND HANDLERS
// ═══════════════════════════════════════════════════════════════

/// <summary>
/// Creates a new app listing in draft state (unpublished).
/// Validates the developer exists, then optionally creates category mappings.
/// </summary>
public sealed class CreateAppListingCommandHandler(
    IAppListingRepository listingRepo,
    IDeveloperProfileRepository devRepo,
    IAppCategoryRepository categoryRepo,
    ICurrentUser currentUser,
    IMarketplaceUnitOfWork uow
) : IRequestHandler<CreateAppListingCommand, Result<Guid>>
{
    /// <summary>Creates listing + wires category mappings in a single transaction.</summary>
    public async Task<Result<Guid>> Handle(CreateAppListingCommand request, CancellationToken ct)
    {
        var developer = await devRepo.GetByIdAsync(request.DeveloperProfileId, ct);
        if (developer is null)
            return Result.Failure<Guid>(Error.NotFound("Developer profile not found"));

        // Security: a caller may only create listings under their OWN developer profile --
        // never one belonging to another tenant's developer registration. Without this check,
        // CreateAppListingCommand's client-supplied DeveloperProfileId was trusted verbatim as
        // long as the id merely existed, letting any caller publish listings that another
        // developer would appear to own. Treated as NotFound (rather than Forbidden) to avoid
        // confirming a foreign DeveloperProfileId's existence to a caller who doesn't own it.
        if (!currentUser.TenantId.HasValue || developer.TenantId != currentUser.TenantId)
            return Result.Failure<Guid>(Error.NotFound("Developer profile not found"));

        var listing = new AppListing
        {
            Id = Guid.NewGuid(),
            PluginId = request.PluginId,
            DeveloperProfileId = request.DeveloperProfileId,
            Name = request.Name,
            Tagline = request.Tagline,
            Description = request.Description,
            IconUrl = request.IconUrl,
            Version = request.Version,
            IsPublished = false,
            IsFeatured = false,
            AverageRating = 0,
            ReviewCount = 0,
            TotalInstalls = 0,
            ActiveInstalls = 0,
        };

        await listingRepo.AddAsync(listing, ct);

        // Wire category mappings
        if (request.CategoryIds is { Count: > 0 })
        {
            var requestedCategoryIds = request.CategoryIds.Distinct().ToList();
            var existingCategoryIds = await categoryRepo.GetExistingIdsAsync(
                requestedCategoryIds,
                ct
            );
            var existingCategoryIdSet = existingCategoryIds.ToHashSet();

            foreach (var categoryId in requestedCategoryIds)
            {
                if (existingCategoryIdSet.Contains(categoryId))
                {
                    var mapping = new AppCategoryMapping
                    {
                        Id = Guid.NewGuid(),
                        AppListingId = listing.Id,
                        AppCategoryId = categoryId,
                    };
                    await listingRepo.AddCategoryMappingAsync(mapping, ct);
                }
            }
        }

        await uow.SaveChangesAsync(ct);
        return Result.Success(listing.Id);
    }
}

/// <summary>
/// Updates the metadata of an existing app listing (name, tagline, description, icon, version).
/// </summary>
public sealed class UpdateAppListingCommandHandler(
    IAppListingRepository repo,
    IDeveloperProfileRepository devRepo,
    ICurrentUser currentUser,
    IMarketplaceUnitOfWork uow
) : IRequestHandler<UpdateAppListingCommand, Result<bool>>
{
    /// <summary>Loads the listing, applies field-level updates, and persists.</summary>
    public async Task<Result<bool>> Handle(UpdateAppListingCommand request, CancellationToken ct)
    {
        var listing = await repo.GetByIdAsync(request.Id, ct);
        if (listing is null)
            return Result.Failure<bool>(Error.NotFound("App listing not found"));

        var ownershipError = await AppListingOwnershipGuard.VerifyAsync(
            listing,
            currentUser,
            devRepo,
            ct
        );
        if (ownershipError is not null)
            return Result.Failure<bool>(ownershipError);

        listing.Name = request.Name;
        listing.Tagline = request.Tagline;
        listing.Description = request.Description;
        listing.IconUrl = request.IconUrl;
        listing.Version = request.Version;

        repo.Update(listing);
        await uow.SaveChangesAsync(ct);
        return Result.Success(true);
    }
}

/// <summary>
/// Publishes an app listing to the public storefront.
/// Prevents double-publishing with a guard check.
/// </summary>
public sealed class PublishAppListingCommandHandler(
    IAppListingRepository repo,
    IDeveloperProfileRepository devRepo,
    ICurrentUser currentUser,
    IMarketplaceUnitOfWork uow,
    IDomainEventPublisher eventPublisher
) : IRequestHandler<PublishAppListingCommand, Result<bool>>
{
    /// <summary>Sets IsPublished = true if not already published.</summary>
    public async Task<Result<bool>> Handle(PublishAppListingCommand request, CancellationToken ct)
    {
        var listing = await repo.GetByIdAsync(request.Id, ct);
        if (listing is null)
            return Result.Failure<bool>(Error.NotFound("App listing not found"));

        var ownershipError = await AppListingOwnershipGuard.VerifyAsync(
            listing,
            currentUser,
            devRepo,
            ct
        );
        if (ownershipError is not null)
            return Result.Failure<bool>(ownershipError);

        if (listing.IsPublished)
            return Result.Failure<bool>(Error.Validation("Listing is already published"));

        listing.IsPublished = true;
        repo.Update(listing);
        await uow.SaveChangesAsync(ct);

        await eventPublisher.PublishAsync(
            new AppPublishedEvent(listing.Id, listing.DeveloperProfileId),
            ct
        );

        return Result.Success(true);
    }
}

/// <summary>
/// Removes an app listing from the public storefront without deleting it.
/// The listing remains accessible to the developer in their dashboard.
/// </summary>
public sealed class UnpublishAppListingCommandHandler(
    IAppListingRepository repo,
    IDeveloperProfileRepository devRepo,
    ICurrentUser currentUser,
    IMarketplaceUnitOfWork uow
) : IRequestHandler<UnpublishAppListingCommand, Result<bool>>
{
    /// <summary>Sets IsPublished = false, hiding the listing from storefront searches.</summary>
    public async Task<Result<bool>> Handle(UnpublishAppListingCommand request, CancellationToken ct)
    {
        var listing = await repo.GetByIdAsync(request.Id, ct);
        if (listing is null)
            return Result.Failure<bool>(Error.NotFound("App listing not found"));

        var ownershipError = await AppListingOwnershipGuard.VerifyAsync(
            listing,
            currentUser,
            devRepo,
            ct
        );
        if (ownershipError is not null)
            return Result.Failure<bool>(ownershipError);

        listing.IsPublished = false;
        repo.Update(listing);
        await uow.SaveChangesAsync(ct);
        return Result.Success(true);
    }
}

/// <summary>
/// Toggles the featured/promoted status of an app listing.
/// Featured apps appear in the storefront hero section.
/// </summary>
public sealed class FeatureAppListingCommandHandler(
    IAppListingRepository repo,
    IDeveloperProfileRepository devRepo,
    ICurrentUser currentUser,
    IMarketplaceUnitOfWork uow
) : IRequestHandler<FeatureAppListingCommand, Result<bool>>
{
    /// <summary>Sets the IsFeatured flag to the requested value.</summary>
    public async Task<Result<bool>> Handle(FeatureAppListingCommand request, CancellationToken ct)
    {
        var listing = await repo.GetByIdAsync(request.Id, ct);
        if (listing is null)
            return Result.Failure<bool>(Error.NotFound("App listing not found"));

        var ownershipError = await AppListingOwnershipGuard.VerifyAsync(
            listing,
            currentUser,
            devRepo,
            ct
        );
        if (ownershipError is not null)
            return Result.Failure<bool>(ownershipError);

        listing.IsFeatured = request.IsFeatured;
        repo.Update(listing);
        await uow.SaveChangesAsync(ct);
        return Result.Success(true);
    }
}

/// <summary>
/// Soft-deletes an app listing. The listing remains in the database
/// but is excluded from all queries by the global query filter.
/// </summary>
public sealed class DeleteAppListingCommandHandler(
    IAppListingRepository repo,
    IDeveloperProfileRepository devRepo,
    ICurrentUser currentUser,
    IMarketplaceUnitOfWork uow
) : IRequestHandler<DeleteAppListingCommand, Result<bool>>
{
    /// <summary>Marks the listing as deleted via soft-delete pattern.</summary>
    public async Task<Result<bool>> Handle(DeleteAppListingCommand request, CancellationToken ct)
    {
        var listing = await repo.GetByIdAsync(request.Id, ct);
        if (listing is null)
            return Result.Failure<bool>(Error.NotFound("App listing not found"));

        var ownershipError = await AppListingOwnershipGuard.VerifyAsync(
            listing,
            currentUser,
            devRepo,
            ct
        );
        if (ownershipError is not null)
            return Result.Failure<bool>(ownershipError);

        repo.Delete(listing);
        await uow.SaveChangesAsync(ct);
        return Result.Success(true);
    }
}

// ═══════════════════════════════════════════════════════════════
//  APP PRICING COMMAND HANDLERS
// ═══════════════════════════════════════════════════════════════

/// <summary>
/// Sets or updates the pricing configuration for an app listing (upsert behavior).
/// If pricing already exists for the listing, it is updated in place;
/// otherwise a new pricing record is created.
/// </summary>
public sealed class SetAppPricingCommandHandler(
    IAppListingRepository listingRepo,
    IAppPricingRepository pricingRepo,
    IDeveloperProfileRepository devRepo,
    ICurrentUser currentUser,
    IMarketplaceUnitOfWork uow
) : IRequestHandler<SetAppPricingCommand, Result<Guid>>
{
    /// <summary>Upserts the pricing configuration for the specified listing.</summary>
    public async Task<Result<Guid>> Handle(SetAppPricingCommand request, CancellationToken ct)
    {
        var listing = await listingRepo.GetByIdAsync(request.AppListingId, ct);
        if (listing is null)
            return Result.Failure<Guid>(Error.NotFound("App listing not found"));

        var ownershipError = await AppListingOwnershipGuard.VerifyAsync(
            listing,
            currentUser,
            devRepo,
            ct
        );
        if (ownershipError is not null)
            return Result.Failure<Guid>(ownershipError);

        if (request.Price < 0)
            return Result.Failure<Guid>(Error.Validation("Price cannot be negative"));

        if (request.TrialDays < 0)
            return Result.Failure<Guid>(Error.Validation("Trial days cannot be negative"));

        var existing = await pricingRepo.GetByListingIdAsync(request.AppListingId, ct);
        if (existing is not null)
        {
            existing.Model = request.Model;
            existing.Price = request.Price;
            existing.Currency = request.Currency;
            existing.TrialDays = request.TrialDays;
            pricingRepo.Update(existing);
            await uow.SaveChangesAsync(ct);
            return Result.Success(existing.Id);
        }

        var pricing = new AppPricing
        {
            Id = Guid.NewGuid(),
            AppListingId = request.AppListingId,
            Model = request.Model,
            Price = request.Price,
            Currency = request.Currency,
            TrialDays = request.TrialDays,
        };

        await pricingRepo.AddAsync(pricing, ct);
        await uow.SaveChangesAsync(ct);
        return Result.Success(pricing.Id);
    }
}

// ═══════════════════════════════════════════════════════════════
//  APP CATEGORY COMMAND HANDLERS
// ═══════════════════════════════════════════════════════════════

/// <summary>
/// Creates a new marketplace category with bilingual names and a unique slug.
/// Validates slug uniqueness to prevent routing conflicts.
/// </summary>
public sealed class CreateAppCategoryCommandHandler(
    IAppCategoryRepository repo,
    ICurrentUser currentUser,
    IMarketplaceUnitOfWork uow
) : IRequestHandler<CreateAppCategoryCommand, Result<Guid>>
{
    /// <summary>Requires platform-protected admin, validates slug uniqueness, then creates and persists the category.</summary>
    public async Task<Result<Guid>> Handle(CreateAppCategoryCommand request, CancellationToken ct)
    {
        if (!currentUser.IsSystemProtectedAdmin)
            return Result.Failure<Guid>(
                Error.Forbidden(
                    "Marketplace.PlatformAdminRequired",
                    "Only platform administrators can manage marketplace categories."
                )
            );

        var existingBySlug = await repo.GetBySlugAsync(request.Slug, ct);
        if (existingBySlug is not null)
            return Result.Failure<Guid>(
                Error.Conflict($"A category with slug '{request.Slug}' already exists")
            );

        var category = new AppCategory
        {
            Id = Guid.NewGuid(),
            NameEn = request.NameEn,
            NameAr = request.NameAr,
            Slug = request.Slug,
            Icon = request.Icon,
            Description = request.Description,
            SortOrder = request.SortOrder,
        };

        await repo.AddAsync(category, ct);
        await uow.SaveChangesAsync(ct);
        return Result.Success(category.Id);
    }
}

/// <summary>
/// Updates an existing marketplace category's metadata (names, slug, icon, etc.).
/// </summary>
public sealed class UpdateAppCategoryCommandHandler(
    IAppCategoryRepository repo,
    ICurrentUser currentUser,
    IMarketplaceUnitOfWork uow
) : IRequestHandler<UpdateAppCategoryCommand, Result<bool>>
{
    /// <summary>Requires platform-protected admin, loads the category by ID, applies updates, and persists.</summary>
    public async Task<Result<bool>> Handle(UpdateAppCategoryCommand request, CancellationToken ct)
    {
        if (!currentUser.IsSystemProtectedAdmin)
            return Result.Failure<bool>(
                Error.Forbidden(
                    "Marketplace.PlatformAdminRequired",
                    "Only platform administrators can manage marketplace categories."
                )
            );

        var category = await repo.GetByIdAsync(request.Id, ct);
        if (category is null)
            return Result.Failure<bool>(Error.NotFound("Category not found"));

        // Validate slug uniqueness on update (same check as create)
        if (category.Slug != request.Slug)
        {
            var existingSlug = await repo.GetBySlugAsync(request.Slug, ct);
            if (existingSlug is not null)
                return Result.Failure<bool>(
                    Error.Conflict($"Category with slug '{request.Slug}' already exists")
                );
        }

        category.NameEn = request.NameEn;
        category.NameAr = request.NameAr;
        category.Slug = request.Slug;
        category.Icon = request.Icon;
        category.Description = request.Description;
        category.SortOrder = request.SortOrder;

        repo.Update(category);
        await uow.SaveChangesAsync(ct);
        return Result.Success(true);
    }
}

/// <summary>
/// Soft-deletes a marketplace category. Existing listing-category mappings
/// remain in the database but the category itself is excluded from queries.
/// </summary>
public sealed class DeleteAppCategoryCommandHandler(
    IAppCategoryRepository repo,
    ICurrentUser currentUser,
    IMarketplaceUnitOfWork uow
) : IRequestHandler<DeleteAppCategoryCommand, Result<bool>>
{
    /// <summary>Requires platform-protected admin, then marks the category as deleted via soft-delete pattern.</summary>
    public async Task<Result<bool>> Handle(DeleteAppCategoryCommand request, CancellationToken ct)
    {
        if (!currentUser.IsSystemProtectedAdmin)
            return Result.Failure<bool>(
                Error.Forbidden(
                    "Marketplace.PlatformAdminRequired",
                    "Only platform administrators can manage marketplace categories."
                )
            );

        var category = await repo.GetByIdAsync(request.Id, ct);
        if (category is null)
            return Result.Failure<bool>(Error.NotFound("Category not found"));

        repo.Delete(category);
        await uow.SaveChangesAsync(ct);
        return Result.Success(true);
    }
}

// ═══════════════════════════════════════════════════════════════
//  APP SUBMISSION COMMAND HANDLERS
// ═══════════════════════════════════════════════════════════════

/// <summary>
/// Submits a specific plugin version for marketplace admin review.
/// Creates both a submission record and a review task for admin assignment.
/// Prevents duplicate pending submissions for the same listing.
/// </summary>
public sealed class SubmitAppForReviewCommandHandler(
    IAppListingRepository listingRepo,
    IAppSubmissionRepository submissionRepo,
    IAppReviewTaskRepository reviewTaskRepo,
    IDeveloperProfileRepository devRepo,
    ICurrentUser currentUser,
    ISecurityScanService securityScanner,
    IMarketplaceUnitOfWork uow,
    IDomainEventPublisher eventPublisher
) : IRequestHandler<SubmitAppForReviewCommand, Result<Guid>>
{
    /// <summary>Verifies listing ownership (D4 NotFound), then creates submission + review task atomically.</summary>
    public async Task<Result<Guid>> Handle(SubmitAppForReviewCommand request, CancellationToken ct)
    {
        var listing = await listingRepo.GetByIdAsync(request.AppListingId, ct);
        if (listing is null)
            return Result.Failure<Guid>(Error.NotFound("App listing not found"));

        var callerTenantId = MarketplaceTenantScope.ResolveCallerTenantId(currentUser);
        if (!callerTenantId.HasValue)
            return Result.Failure<Guid>(Error.NotFound("App listing not found"));

        var callerProfile = await devRepo.GetByTenantIdAsync(callerTenantId.Value, ct);
        if (callerProfile is null || callerProfile.Id != listing.DeveloperProfileId)
            return Result.Failure<Guid>(Error.NotFound("App listing not found"));

        var existingPending = await submissionRepo.GetPendingByListingAsync(
            request.AppListingId,
            ct
        );
        if (existingPending is not null)
            return Result.Failure<Guid>(
                Error.Conflict("A submission is already pending review for this listing")
            );

        // G4: Security scan — reject submissions with malicious manifest content
        if (!string.IsNullOrWhiteSpace(request.ManifestJson))
        {
            var scanResult = await securityScanner.ScanManifestAsync(request.ManifestJson, ct);
            if (!scanResult.IsSafe)
                return Result.Failure<Guid>(
                    Error.Validation(
                        $"Submission rejected by security scan. Violations: {string.Join("; ", scanResult.Violations)}"
                    )
                );
        }

        var submission = new AppSubmission
        {
            Id = Guid.NewGuid(),
            AppListingId = request.AppListingId,
            PluginVersionId = request.PluginVersionId,
            Status = SubmissionStatus.Submitted,
            SubmittedAt = DateTime.UtcNow,
        };

        await submissionRepo.AddAsync(submission, ct);

        var reviewTask = new AppReviewTask
        {
            Id = Guid.NewGuid(),
            AppSubmissionId = submission.Id,
            Status = ReviewTaskStatus.Pending,
            Feedback = string.Empty,
        };

        await reviewTaskRepo.AddAsync(reviewTask, ct);
        await uow.SaveChangesAsync(ct);

        await eventPublisher.PublishAsync(
            new SubmissionCreatedEvent(submission.Id, submission.AppListingId),
            ct
        );

        return Result.Success(submission.Id);
    }
}

/// <summary>
/// Admin approves a pending submission, auto-publishing the associated listing.
/// Updates both the submission status and the review task with feedback.
/// </summary>
public sealed class ApproveSubmissionCommandHandler(
    IAppSubmissionRepository submissionRepo,
    IAppReviewTaskRepository reviewTaskRepo,
    IAppListingRepository listingRepo,
    ICurrentUser currentUser,
    IMarketplaceUnitOfWork uow,
    IDomainEventPublisher eventPublisher
) : IRequestHandler<ApproveSubmissionCommand, Result<bool>>
{
    /// <summary>Requires platform-protected admin, approves submission, marks review task, and auto-publishes listing.</summary>
    public async Task<Result<bool>> Handle(ApproveSubmissionCommand request, CancellationToken ct)
    {
        if (!currentUser.IsSystemProtectedAdmin)
            return Result.Failure<bool>(
                Error.Forbidden(
                    "Marketplace.PlatformAdminRequired",
                    "Only platform administrators can review app submissions."
                )
            );

        var submission = await submissionRepo.GetByIdWithDetailsAsync(request.SubmissionId, ct);
        if (submission is null)
            return Result.Failure<bool>(Error.NotFound("Submission not found"));

        if (submission.Status == SubmissionStatus.Approved)
            return Result.Failure<bool>(Error.Validation("Submission is already approved"));

        submission.Status = SubmissionStatus.Approved;
        submission.ReviewedAt = DateTime.UtcNow;
        submissionRepo.Update(submission);

        if (submission.ReviewTask is not null)
        {
            submission.ReviewTask.Status = ReviewTaskStatus.Approved;
            submission.ReviewTask.Feedback = request.Feedback;
            reviewTaskRepo.Update(submission.ReviewTask);
        }

        var listing = await listingRepo.GetByIdAsync(submission.AppListingId, ct);
        if (listing is not null)
        {
            listing.IsPublished = true;
            listingRepo.Update(listing);
        }

        await uow.SaveChangesAsync(ct);

        await eventPublisher.PublishAsync(
            new SubmissionApprovedEvent(submission.Id, submission.AppListingId),
            ct
        );

        return Result.Success(true);
    }
}

/// <summary>
/// Admin rejects a submission with feedback. Developer must fix issues and resubmit.
/// </summary>
public sealed class RejectSubmissionCommandHandler(
    IAppSubmissionRepository submissionRepo,
    IAppReviewTaskRepository reviewTaskRepo,
    ICurrentUser currentUser,
    IMarketplaceUnitOfWork uow,
    IDomainEventPublisher eventPublisher
) : IRequestHandler<RejectSubmissionCommand, Result<bool>>
{
    /// <summary>Requires platform-protected admin, marks submission as rejected, and records reviewer feedback.</summary>
    public async Task<Result<bool>> Handle(RejectSubmissionCommand request, CancellationToken ct)
    {
        if (!currentUser.IsSystemProtectedAdmin)
            return Result.Failure<bool>(
                Error.Forbidden(
                    "Marketplace.PlatformAdminRequired",
                    "Only platform administrators can review app submissions."
                )
            );

        var submission = await submissionRepo.GetByIdWithDetailsAsync(request.SubmissionId, ct);
        if (submission is null)
            return Result.Failure<bool>(Error.NotFound("Submission not found"));

        if (submission.Status != SubmissionStatus.Submitted)
            return Result.Failure<bool>(
                Error.Validation(
                    $"Can only reject submissions in 'Submitted' status (current: {submission.Status})"
                )
            );

        submission.Status = SubmissionStatus.Rejected;
        submission.ReviewedAt = DateTime.UtcNow;
        submissionRepo.Update(submission);

        if (submission.ReviewTask is not null)
        {
            submission.ReviewTask.Status = ReviewTaskStatus.Rejected;
            submission.ReviewTask.Feedback = request.Feedback;
            reviewTaskRepo.Update(submission.ReviewTask);
        }

        await uow.SaveChangesAsync(ct);

        await eventPublisher.PublishAsync(
            new SubmissionRejectedEvent(submission.Id, submission.AppListingId, request.Feedback),
            ct
        );

        return Result.Success(true);
    }
}

/// <summary>
/// Admin requests specific revisions before re-evaluating the submission.
/// The submission transitions to RevisionsRequested status.
/// </summary>
public sealed class RequestRevisionsCommandHandler(
    IAppSubmissionRepository submissionRepo,
    IAppReviewTaskRepository reviewTaskRepo,
    ICurrentUser currentUser,
    IMarketplaceUnitOfWork uow
) : IRequestHandler<RequestRevisionsCommand, Result<bool>>
{
    /// <summary>Requires platform-protected admin and sets submission status to RevisionsRequested with revision notes.</summary>
    public async Task<Result<bool>> Handle(RequestRevisionsCommand request, CancellationToken ct)
    {
        if (!currentUser.IsSystemProtectedAdmin)
            return Result.Failure<bool>(
                Error.Forbidden(
                    "Marketplace.PlatformAdminRequired",
                    "Only platform administrators can review app submissions."
                )
            );

        var submission = await submissionRepo.GetByIdWithDetailsAsync(request.SubmissionId, ct);
        if (submission is null)
            return Result.Failure<bool>(Error.NotFound("Submission not found"));

        if (submission.Status != SubmissionStatus.Submitted)
            return Result.Failure<bool>(
                Error.Validation(
                    $"Can only request revisions on submissions in 'Submitted' status (current: {submission.Status})"
                )
            );

        submission.Status = SubmissionStatus.RevisionsRequested;
        submission.ReviewedAt = DateTime.UtcNow;
        submissionRepo.Update(submission);

        if (submission.ReviewTask is not null)
        {
            submission.ReviewTask.Feedback = request.Feedback;
            reviewTaskRepo.Update(submission.ReviewTask);
        }

        await uow.SaveChangesAsync(ct);
        return Result.Success(true);
    }
}

// ═══════════════════════════════════════════════════════════════
//  APP REVIEW COMMAND HANDLERS
// ═══════════════════════════════════════════════════════════════

/// <summary>
/// Creates a new user review for an app listing. Enforces one review per user per app.
/// Automatically recalculates the listing's average rating and review count.
/// </summary>
public sealed class CreateAppReviewCommandHandler(
    IAppReviewRepository reviewRepo,
    IAppListingRepository listingRepo,
    ICurrentUser currentUser,
    IMarketplaceUnitOfWork uow,
    IDomainEventPublisher eventPublisher
) : IRequestHandler<CreateAppReviewCommand, Result<Guid>>
{
    /// <summary>Creates the review, persists it, then recalculates rating aggregates.</summary>
    public async Task<Result<Guid>> Handle(CreateAppReviewCommand request, CancellationToken ct)
    {
        // Security: TenantId/UserId must never be trusted from the request body -- always
        // derive them from the caller's authenticated session. Otherwise any caller could post
        // a review attributed to any tenant/user id of their choosing.
        if (!currentUser.TenantId.HasValue || !currentUser.Id.HasValue)
            return Result.Failure<Guid>(
                Error.Forbidden("An authenticated tenant user is required to post a review.")
            );

        var tenantId = currentUser.TenantId.Value;
        var userId = currentUser.Id.Value;

        var listing = await listingRepo.GetByIdAsync(request.AppListingId, ct);
        if (listing is null)
            return Result.Failure<Guid>(Error.NotFound("App listing not found"));

        var existing = await reviewRepo.GetByUserAndListingAsync(userId, request.AppListingId, ct);
        if (existing is not null)
            return Result.Failure<Guid>(Error.Conflict("You have already reviewed this app"));

        if (request.Rating < 1 || request.Rating > 5)
            return Result.Failure<Guid>(Error.Validation("Rating must be between 1 and 5"));

        var review = new AppReview
        {
            Id = Guid.NewGuid(),
            AppListingId = request.AppListingId,
            TenantId = tenantId,
            UserId = userId,
            Rating = request.Rating,
            Title = request.Title,
            Content = request.Content,
        };

        await reviewRepo.AddAsync(review, ct);

        // H-09: Flush the new review to the database FIRST so that
        // CalculateRatingAsync includes it in the aggregate query.
        await uow.SaveChangesAsync(ct);

        var (avgRating, reviewCount) = await reviewRepo.CalculateRatingAsync(
            request.AppListingId,
            ct
        );
        listing.AverageRating = avgRating;
        listing.ReviewCount = reviewCount;
        listingRepo.Update(listing);

        await uow.SaveChangesAsync(ct);

        await eventPublisher.PublishAsync(
            new ReviewCreatedEvent(review.Id, review.AppListingId, review.TenantId, review.Rating),
            ct
        );

        return Result.Success(review.Id);
    }
}

/// <summary>
/// Admin-moderates an app review by soft-deleting it.
/// Automatically recalculates the listing's average rating after removal.
/// </summary>
public sealed class DeleteAppReviewCommandHandler(
    IAppReviewRepository reviewRepo,
    IAppListingRepository listingRepo,
    ICurrentUser currentUser,
    IMarketplaceUnitOfWork uow
) : IRequestHandler<DeleteAppReviewCommand, Result<bool>>
{
    /// <summary>Soft-deletes the review after verifying owning tenant or platform admin (D4 NotFound), then recalculates rating aggregates.</summary>
    public async Task<Result<bool>> Handle(DeleteAppReviewCommand request, CancellationToken ct)
    {
        var review = await reviewRepo.GetByIdAsync(request.Id, ct);
        if (review is null || !MarketplaceTenantScope.CanAccessTenant(currentUser, review.TenantId))
            return Result.Failure<bool>(Error.NotFound("Review not found"));

        var listingId = review.AppListingId;
        reviewRepo.Delete(review);

        // H-10: Flush the soft-delete to the database FIRST so that
        // CalculateRatingAsync excludes the deleted review from the aggregate.
        await uow.SaveChangesAsync(ct);

        var listing = await listingRepo.GetByIdAsync(listingId, ct);
        if (listing is not null)
        {
            var (avgRating, reviewCount) = await reviewRepo.CalculateRatingAsync(listingId, ct);
            listing.AverageRating = avgRating;
            listing.ReviewCount = reviewCount;
            listingRepo.Update(listing);
        }

        await uow.SaveChangesAsync(ct);
        return Result.Success(true);
    }
}

// ═══════════════════════════════════════════════════════════════
//  APP PURCHASE COMMAND HANDLERS
// ═══════════════════════════════════════════════════════════════

/// <summary>
/// Records a purchase transaction when a tenant buys a paid app.
/// Validates publication status, prevents double-purchases, looks up pricing,
/// and increments install counters on the listing.
/// </summary>
public sealed class PurchaseAppCommandHandler(
    IAppPurchaseRepository purchaseRepo,
    IAppListingRepository listingRepo,
    IAppPricingRepository pricingRepo,
    ICurrentUser currentUser,
    IMarketplaceUnitOfWork uow,
    IDomainEventPublisher eventPublisher
) : IRequestHandler<PurchaseAppCommand, Result<Guid>>
{
    /// <summary>Creates purchase record, resolves pricing, and increments install counters.</summary>
    public async Task<Result<Guid>> Handle(PurchaseAppCommand request, CancellationToken ct)
    {
        // Security [FINANCIAL]: TenantId must never be trusted from the request body -- always
        // derive it from the caller's authenticated session. AmountPaid is already
        // server-derived from AppPricing below (safe); only purchase/install ATTRIBUTION --
        // who gets credited for the purchase -- was at risk of being spoofed.
        if (!currentUser.TenantId.HasValue)
            return Result.Failure<Guid>(
                Error.Forbidden("A tenant context is required to purchase an app.")
            );

        var tenantId = currentUser.TenantId.Value;

        var listing = await listingRepo.GetByIdAsync(request.AppListingId, ct);
        if (listing is null)
            return Result.Failure<Guid>(Error.NotFound("App listing not found"));

        if (!listing.IsPublished)
            return Result.Failure<Guid>(Error.Validation("App listing is not published"));

        var existing = await purchaseRepo.GetByTenantAndListingAsync(
            tenantId,
            request.AppListingId,
            ct
        );
        if (existing is not null)
            return Result.Failure<Guid>(
                Error.Conflict("This app has already been purchased by this tenant")
            );

        var pricing = await pricingRepo.GetByListingIdAsync(request.AppListingId, ct);

        var purchase = new AppPurchase
        {
            Id = Guid.NewGuid(),
            AppListingId = request.AppListingId,
            TenantId = tenantId,
            PurchaseDate = DateTime.UtcNow,
            AmountPaid = pricing?.Price ?? 0,
            Currency = pricing?.Currency ?? "USD",
            Status = "Completed",
        };

        await purchaseRepo.AddAsync(purchase, ct);

        listing.TotalInstalls++;
        listing.ActiveInstalls++;
        listingRepo.Update(listing);

        await uow.SaveChangesAsync(ct);

        await eventPublisher.PublishAsync(
            new AppPurchasedEvent(
                purchase.Id,
                purchase.AppListingId,
                purchase.TenantId,
                purchase.AmountPaid
            ),
            ct
        );

        return Result.Success(purchase.Id);
    }
}
