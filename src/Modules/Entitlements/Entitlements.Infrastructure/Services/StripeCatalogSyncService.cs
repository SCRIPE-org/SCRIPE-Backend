// FILE-EXCEPTION: file length
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Entitlements.Infrastructure.Payment;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Stripe;

namespace Entitlements.Infrastructure.Services;

/// <summary>
/// Infrastructure implementation of IStripeCatalogSyncService.
/// Creates/updates Stripe Coupons and Promotion Codes for eligible promotions.
///
/// Eligibility criteria (R12):
///   - Edition.IsSelfServiceEnabled = true AND IsContactSalesOnly = false
///   - Promotion.IsActive = true
///   - Promotion.ApplicableCycle = null (cycle-restricted promos are not Stripe-representable)
///   - FixedAmount must have DiscountCurrency set
///   - NotSyncable editions (Free/Ultimate) are skipped automatically
///
/// Thread-safety: this is a scoped service — one instance per scope (background job creates its own scope).
/// </summary>
public sealed class StripeCatalogSyncService : IStripeCatalogSyncService
{
    private readonly IEditionPromotionRepository _promotionRepo;
    private readonly IEditionRepository _editionRepo;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly StripeSettings _stripe;
    private readonly ILogger<StripeCatalogSyncService> _logger;

    public StripeCatalogSyncService(
        IEditionPromotionRepository promotionRepo,
        IEditionRepository editionRepo,
        IEntitlementsUnitOfWork unitOfWork,
        IOptions<StripeSettings> stripe,
        ILogger<StripeCatalogSyncService> logger
    )
    {
        _promotionRepo = promotionRepo;
        _editionRepo = editionRepo;
        _unitOfWork = unitOfWork;
        _stripe = stripe.Value;
        _logger = logger;
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  SyncPromotionAsync
    // ─────────────────────────────────────────────────────────────────────────

    /// <inheritdoc />
    public async Task SyncPromotionAsync(Guid promotionId, CancellationToken ct = default)
    {
        var promotion = await _promotionRepo.GetByIdAsync(promotionId, ct);
        if (promotion is null)
        {
            _logger.LogWarning(
                "[StripeCatalogSync] Promotion {Id} not found — skipping sync",
                promotionId
            );
            return;
        }

        await SyncSingleAsync(promotion, ct);
        await _unitOfWork.SaveChangesAsync(ct);
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  ReconcileAllAsync
    // ─────────────────────────────────────────────────────────────────────────

    /// <inheritdoc />
    public async Task<int> ReconcileAllAsync(CancellationToken ct = default)
    {
        _logger.LogInformation("[StripeCatalogSync] Starting nightly reconcile...");

        // Fetch all active editions that are self-service (can be synced)
        var (editions, _) = await _editionRepo.GetPagedAsync(
            page: 1,
            pageSize: 500,
            search: null,
            includeRetired: false,
            ct: ct
        );

        var eligibleEditions = editions
            .Where(e =>
                e.IsSelfServiceEnabled
                && !e.IsContactSalesOnly
                && !e.IsRetired
                && !e.IsInternal
            )
            .ToList();

        int synced = 0;

        foreach (var edition in eligibleEditions)
        {
            var promotions = await _promotionRepo.GetByEditionAsync(edition.Id, ct);
            var pending = promotions
                .Where(p =>
                    p.IsActive && p.SyncStatus is PromoSyncStatus.Pending or PromoSyncStatus.Failed
                )
                .ToList();

            foreach (var promo in pending)
            {
                try
                {
                    await SyncSingleAsync(promo, ct);
                    synced++;
                }
                catch (Exception ex)
                {
                    _logger.LogError(
                        ex,
                        "[StripeCatalogSync] Reconcile failed for promotion {PromoId} (Edition {EditionId})",
                        promo.Id,
                        edition.Id
                    );
                }
            }
        }

        if (synced > 0)
            await _unitOfWork.SaveChangesAsync(ct);

        _logger.LogInformation(
            "[StripeCatalogSync] Reconcile complete — synced {Count} promotions",
            synced
        );
        return synced;
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  ArchivePromotionAsync
    // ─────────────────────────────────────────────────────────────────────────

    /// <inheritdoc />
    public async Task ArchivePromotionAsync(Guid promotionId, CancellationToken ct = default)
    {
        var promotion = await _promotionRepo.GetByIdAsync(promotionId, ct);
        if (promotion?.StripeCouponId is null)
            return;

        try
        {
            ConfigureStripeKey();
            var couponService = new CouponService();
            // Stripe archive = delete the coupon (Stripe soft-archives it internally)
            await couponService.DeleteAsync(promotion.StripeCouponId, cancellationToken: ct);
            _logger.LogInformation(
                "[StripeCatalogSync] Archived Stripe coupon {CouponId} for promotion {PromoId}",
                promotion.StripeCouponId,
                promotionId
            );
        }
        catch (StripeException ex) when (ex.HttpStatusCode == System.Net.HttpStatusCode.NotFound)
        {
            // Already gone from Stripe — that's fine
            _logger.LogWarning(
                "[StripeCatalogSync] Coupon {CouponId} not found on Stripe (already deleted) — skipping archive",
                promotion.StripeCouponId
            );
        }
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  PRIVATE — core sync logic
    // ─────────────────────────────────────────────────────────────────────────

    private async Task SyncSingleAsync(EditionPromotion promotion, CancellationToken ct)
    {
        // Guard: NotSyncable promotions are never pushed to Stripe
        if (promotion.SyncStatus == PromoSyncStatus.NotSyncable)
        {
            _logger.LogDebug(
                "[StripeCatalogSync] Skipping NotSyncable promotion {PromoId}",
                promotion.Id
            );
            return;
        }

        var parentEdition = await _editionRepo.GetByIdAsync(promotion.EditionId, ct);
        if (parentEdition is { IsInternal: true })
        {
            MarkNotSyncable(
                promotion,
                "Internal company editions are not eligible for Stripe catalog synchronization"
            );
            return;
        }

        // Guard: cycle-restricted promos cannot be expressed in Stripe v1 (R12)
        if (promotion.ApplicableCycle.HasValue)
        {
            MarkNotSyncable(
                promotion,
                "ApplicableCycle is set — not representable in Stripe v1 coupon API"
            );
            return;
        }

        // Guard: FixedAmount must have a currency
        if (promotion.Type == PromotionType.FixedAmount && !promotion.DiscountCurrency.HasValue)
        {
            MarkNotSyncable(promotion, "FixedAmount discount must have DiscountCurrency set");
            return;
        }

        try
        {
            ConfigureStripeKey();

            // ── Step 1: Ensure Stripe Coupon exists ──
            var couponId = await EnsureCouponAsync(promotion, ct);
            promotion.StripeCouponId = couponId;

            // ── Step 2: Ensure Stripe Promotion Code exists (if promo code is set) ──
            if (!string.IsNullOrWhiteSpace(promotion.PromoCode))
            {
                var promoCodeId = await EnsurePromotionCodeAsync(promotion, couponId, ct);
                promotion.StripePromotionCodeId = promoCodeId;
            }

            // ── Step 3: Mark synced ──
            promotion.SyncStatus = PromoSyncStatus.Synced;
            promotion.SyncError = null;
            promotion.LastSyncedAt = DateTime.UtcNow;

            _logger.LogInformation(
                "[StripeCatalogSync] Promotion {PromoId} synced — coupon={CouponId} promoCode={PromoCodeId}",
                promotion.Id,
                couponId,
                promotion.StripePromotionCodeId
            );
        }
        catch (StripeException ex)
        {
            promotion.SyncStatus = PromoSyncStatus.Failed;
            promotion.SyncError = $"Stripe error {ex.StripeError?.Code}: {ex.Message}";
            _logger.LogError(
                ex,
                "[StripeCatalogSync] Stripe error syncing promotion {PromoId}",
                promotion.Id
            );
        }
        catch (Exception ex)
        {
            promotion.SyncStatus = PromoSyncStatus.Failed;
            promotion.SyncError = ex.Message;
            _logger.LogError(
                ex,
                "[StripeCatalogSync] Unexpected error syncing promotion {PromoId}",
                promotion.Id
            );
        }
    }

    private async Task<string> EnsureCouponAsync(EditionPromotion promotion, CancellationToken ct)
    {
        // Re-use the existing Stripe coupon if already created
        if (!string.IsNullOrWhiteSpace(promotion.StripeCouponId))
        {
            _logger.LogDebug(
                "[StripeCatalogSync] Reusing existing coupon {CouponId} for promotion {PromoId}",
                promotion.StripeCouponId,
                promotion.Id
            );
            return promotion.StripeCouponId;
        }

        var options = new CouponCreateOptions
        {
            Name = promotion.Name,
            Currency =
                promotion.Type == PromotionType.FixedAmount
                    ? promotion.DiscountCurrency!.Value.ToString().ToLowerInvariant()
                    : null,
            AmountOff =
                promotion.Type == PromotionType.FixedAmount
                    ? (long)(promotion.DiscountValue * 100)
                    : null,
            PercentOff =
                promotion.Type == PromotionType.Percentage ? promotion.DiscountValue : null,
            Duration = MapDuration(promotion.DurationType),
            DurationInMonths =
                promotion.DurationType == PromotionDurationType.Months
                    ? promotion.DurationMonths
                    : null,
            MaxRedemptions = promotion.MaxRedemptions,
            RedeemBy = promotion.ValidUntil,
            Metadata = new Dictionary<string, string>
            {
                ["scripe_promotion_id"] = promotion.Id.ToString(),
                ["edition_id"] = promotion.EditionId.ToString(),
            },
        };

        var service = new CouponService();
        var coupon = await service.CreateAsync(options, cancellationToken: ct);
        return coupon.Id;
    }

    private async Task<string> EnsurePromotionCodeAsync(
        EditionPromotion promotion,
        string couponId,
        CancellationToken ct
    )
    {
        // Re-use the existing promotion code if already created
        if (!string.IsNullOrWhiteSpace(promotion.StripePromotionCodeId))
        {
            _logger.LogDebug(
                "[StripeCatalogSync] Reusing existing promotion code {PromoCodeId} for promotion {PromoId}",
                promotion.StripePromotionCodeId,
                promotion.Id
            );
            return promotion.StripePromotionCodeId;
        }

        var options = new PromotionCodeCreateOptions
        {
            Code = promotion.PromoCode,
            Active = promotion.IsActive,
            MaxRedemptions = promotion.MaxRedemptions,
            ExpiresAt = promotion.ValidUntil,
            Metadata = new Dictionary<string, string>
            {
                ["scripe_promotion_id"] = promotion.Id.ToString(),
            },
        };
        // The "coupon" parameter must be set — use AddExtraParam for SDK version compatibility
        options.AddExtraParam("coupon", couponId);

        var service = new PromotionCodeService();
        var promoCode = await service.CreateAsync(options, cancellationToken: ct);
        return promoCode.Id;
    }

    private void ConfigureStripeKey()
    {
        if (!string.IsNullOrWhiteSpace(_stripe.SecretKey))
            StripeConfiguration.ApiKey = _stripe.SecretKey;
    }

    private static void MarkNotSyncable(EditionPromotion promotion, string reason)
    {
        promotion.SyncStatus = PromoSyncStatus.NotSyncable;
        promotion.SyncError = reason;
    }

    private static string MapDuration(PromotionDurationType type) =>
        type switch
        {
            PromotionDurationType.Once => "once",
            PromotionDurationType.Forever => "forever",
            PromotionDurationType.Months => "repeating",
            _ => "once",
        };
}
