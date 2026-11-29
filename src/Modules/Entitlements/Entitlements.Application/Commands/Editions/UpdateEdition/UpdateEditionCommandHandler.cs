using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.Editions.UpdateEdition;
using Entitlements.Application.Services;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Enums;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Commands.Editions.UpdateEdition;

/// <summary>Handler for UpdateEditionCommand.</summary>
/// <summary>
/// Represents the UpdateEditionCommandHandler type.
/// </summary>
public sealed class UpdateEditionCommandHandler : IRequestHandler<UpdateEditionCommand, Result>
{
    private readonly IEditionRepository _editionRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;

    public UpdateEditionCommandHandler(
        IEditionRepository editionRepo,
        IIdEncryptionService idEncryption,
        IEntitlementsUnitOfWork unitOfWork,
        ILocalizer localizer
    )
    {
        _editionRepo = editionRepo;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _l = localizer;
    }

    public async Task<Result> Handle(UpdateEditionCommand request, CancellationToken ct)
    {
        var decryptedId = _idEncryption.TryDecrypt(request.Id);
        if (decryptedId is null || decryptedId == Guid.Empty)
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("edition") }]
            );
        var id = decryptedId.Value;

        var edition = await _editionRepo.GetByIdAsync(id, ct);
        if (edition == null || edition.IsDeleted)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("edition"));

        if (edition.IsInternal)
            return InternalProtectionGuard.ForbiddenEdition(_l);

        if (await _editionRepo.NameExistsAsync(request.Name, id, ct))
            return Error.Conflict(ErrorCodes.AlreadyExists, _l.AlreadyExists("edition"));

        // â”€â”€ Free Edition Invariants â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
        // Compute the FINAL billing state after the update (patch semantics).
        var willAllowMonthly = request.AllowMonthly ?? edition.AllowMonthly;
        var willAllowYearly = request.AllowYearly ?? edition.AllowYearly;
        var willAllowLifetime = request.AllowLifetime ?? edition.AllowLifetime;
        var willAllowTrial = request.AllowTrial ?? edition.AllowTrial;
        var willBeFree =
            edition.Scope != EditionScope.Internal
            && !willAllowMonthly
            && !willAllowYearly
            && !willAllowLifetime
            && !willAllowTrial;

        // Resolve the final category ID (patch semantics).
        Guid? effectiveCategoryId = edition.EditionCategoryId;
        if (request.EditionCategoryId != null)
        {
            effectiveCategoryId = string.IsNullOrEmpty(request.EditionCategoryId)
                ? null
                : (
                    _idEncryption.TryDecrypt(request.EditionCategoryId) is { } cid
                    && cid != Guid.Empty
                        ? cid
                        : null
                );
        }

        if (willBeFree && effectiveCategoryId.HasValue)
        {
            // Rule 1: Only one free edition per category (exclude self from count).
            var existingFreeCount = await _editionRepo.CountFreeEditionsByCategoryAsync(
                effectiveCategoryId.Value,
                excludeEditionId: id,
                ct
            );
            if (existingFreeCount > 0)
                return Error.Conflict(
                    "free_edition_exists",
                    "A free edition already exists in this category. Only one free edition per category is allowed."
                );

            // Rule 2: Free tier auto-corrected to sit below the lowest paid tier.
            var finalTier = request.TierLevel ?? edition.TierLevel;
            var minPaidTier = await _editionRepo.GetMinPaidTierLevelByCategoryAsync(
                effectiveCategoryId.Value,
                excludeEditionId: id,
                ct
            );
            if (minPaidTier.HasValue && finalTier >= minPaidTier.Value)
            {
                // Silently override: force free to TierLevel = minPaidTier - 1 (minimum 0).
                request = request with
                {
                    TierLevel = Math.Max(0, minPaidTier.Value - 1),
                };
            }
        }

        edition.Name = request.Name;
        edition.DisplayNameEn = request.DisplayNameEn;
        edition.DisplayNameAr = request.DisplayNameAr;
        edition.Description = request.Description;
        edition.Tagline = request.Tagline;
        // RecommendationLabels: null means "don't change", empty string means "clear"
        if (request.RecommendationLabels != null)
            edition.RecommendationLabels = string.IsNullOrEmpty(request.RecommendationLabels)
                ? null
                : request.RecommendationLabels;

        // Parse and set overflow policy if provided
        if (!string.IsNullOrEmpty(request.OverflowPolicy))
        {
            if (
                Enum.TryParse<OverflowPolicy>(
                    request.OverflowPolicy,
                    ignoreCase: true,
                    out var policy
                )
            )
                edition.OverflowPolicy = policy;
        }

        // Set fallback edition with circular chain prevention
        if (request.FallbackEditionId != null)
        {
            if (string.IsNullOrEmpty(request.FallbackEditionId))
            {
                // Empty string = clear fallback
                edition.FallbackEditionId = null;
            }
            else
            {
                var decryptedFallbackId = _idEncryption.TryDecrypt(request.FallbackEditionId);
                if (decryptedFallbackId is null || decryptedFallbackId == Guid.Empty)
                    return Error.Validation(
                        ErrorCodes.ValidationFailed,
                        "Invalid fallback edition ID."
                    );
                var fallbackId = decryptedFallbackId.Value;

                if (fallbackId == id)
                    return Error.Validation(
                        ErrorCodes.ValidationFailed,
                        "An edition cannot be its own fallback."
                    );

                // Walk the chain to prevent circular references: Aâ†’Bâ†’Câ†’A
                var visited = new HashSet<Guid> { id };
                Guid? walkId = fallbackId;
                while (walkId.HasValue)
                {
                    if (visited.Contains(walkId.Value))
                        return Error.Validation(
                            ErrorCodes.ValidationFailed,
                            "Circular fallback chain detected."
                        );
                    visited.Add(walkId.Value);
                    var walkEdition = await _editionRepo.GetByIdAsync(walkId.Value, ct);
                    walkId = walkEdition?.FallbackEditionId;
                }

                var fallback = await _editionRepo.GetByIdAsync(fallbackId, ct);
                if (fallback == null || fallback.IsDeleted || fallback.IsRetired)
                    return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("fallback edition"));

                edition.FallbackEditionId = fallbackId;
            }
        }

        // â”€â”€ Billing Controls (patch only if provided) â”€â”€
        if (request.AllowMonthly.HasValue)
            edition.AllowMonthly = request.AllowMonthly.Value;
        if (request.AllowYearly.HasValue)
            edition.AllowYearly = request.AllowYearly.Value;
        if (request.AllowLifetime.HasValue)
            edition.AllowLifetime = request.AllowLifetime.Value;
        if (request.AllowTrial.HasValue)
            edition.AllowTrial = request.AllowTrial.Value;
        if (request.TrialDurationDays.HasValue)
            edition.TrialDurationDays = request.TrialDurationDays.Value;
        if (request.TrialIsFree.HasValue)
            edition.TrialIsFree = request.TrialIsFree.Value;
        if (request.TrialDiscountPercent.HasValue)
            edition.TrialDiscountPercent = request.TrialDiscountPercent.Value;
        if (request.GracePeriodDays.HasValue)
            edition.GracePeriodDays = request.GracePeriodDays.Value;
        if (request.MaxActiveSubscriptions.HasValue)
            edition.MaxActiveSubscriptions = request.MaxActiveSubscriptions.Value;
        if (request.TierLevel.HasValue)
            edition.TierLevel = request.TierLevel.Value;
        // â”€â”€ Self-Service Controls â”€â”€
        if (request.IsSelfServiceEnabled.HasValue)
            edition.IsSelfServiceEnabled = request.IsSelfServiceEnabled.Value;
        if (request.IsContactSalesOnly.HasValue)
            edition.IsContactSalesOnly = request.IsContactSalesOnly.Value;
        // â”€â”€ Category â”€â”€ (reuse effectiveCategoryId computed above -- avoid decrypting twice)
        if (request.EditionCategoryId != null)
        {
            edition.EditionCategoryId = effectiveCategoryId;
        }
        // â”€â”€ Stripe Connect commission override (null = clear, value = set) â”€â”€
        if (request.ConnectCommissionRate.HasValue)
            edition.ConnectCommissionRate =
                request.ConnectCommissionRate.Value == 0
                    ? null
                    : request.ConnectCommissionRate.Value;

        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}
