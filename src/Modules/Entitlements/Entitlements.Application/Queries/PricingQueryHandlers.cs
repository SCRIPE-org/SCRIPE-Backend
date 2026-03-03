using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Messaging;
using Core.Domain.Enums;
using Entitlements.Application.Abstractions;
using Entitlements.Application.DTOs;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Queries;

// ═══════════════════════════════════════════════════════════════
// GET EDITION PRICES
// ═══════════════════════════════════════════════════════════════

public sealed class GetEditionPricesQueryHandler
    : IQueryHandler<GetEditionPricesQuery, EditionPriceListResponse>
{
    private readonly IEditionPriceRepository _priceRepo;
    private readonly IEditionRepository _editionRepo;
    private readonly IIdEncryptionService _idEncryption;

    public GetEditionPricesQueryHandler(
        IEditionPriceRepository priceRepo,
        IEditionRepository editionRepo,
        IIdEncryptionService idEncryption
    )
    {
        _priceRepo = priceRepo;
        _editionRepo = editionRepo;
        _idEncryption = idEncryption;
    }

    public async Task<Result<EditionPriceListResponse>> Handle(
        GetEditionPricesQuery request,
        CancellationToken ct
    )
    {
        var editionId = _idEncryption.Decrypt(request.EditionId);
        if (editionId == Guid.Empty)
            return Error.NotFound(ErrorCodes.InvalidId, "Invalid edition ID.");

        var edition = await _editionRepo.GetByIdAsync(editionId, ct);
        if (edition == null || edition.IsDeleted)
            return Error.NotFound(ErrorCodes.NotFound, "Edition not found.");

        var prices = await _priceRepo.GetByEditionAsync(editionId, ct);

        var response = new EditionPriceListResponse(
            EditionId: _idEncryption.Encrypt(editionId),
            EditionName: edition.Name,
            Prices: prices
                .Select(p => new EditionPriceResponse(
                    EditionId: _idEncryption.Encrypt(p.EditionId),
                    Currency: p.Currency.ToString(),
                    BillingCycle: p.BillingCycle.ToString(),
                    Amount: p.Amount
                ))
                .ToList()
        );

        return response;
    }
}

// ═══════════════════════════════════════════════════════════════
// PREVIEW PRICE
// ═══════════════════════════════════════════════════════════════

public sealed class PreviewPriceQueryHandler : IQueryHandler<PreviewPriceQuery, decimal>
{
    private readonly ISubscriptionPricingService _pricingService;
    private readonly IIdEncryptionService _idEncryption;

    public PreviewPriceQueryHandler(
        ISubscriptionPricingService pricingService,
        IIdEncryptionService idEncryption
    )
    {
        _pricingService = pricingService;
        _idEncryption = idEncryption;
    }

    public async Task<Result<decimal>> Handle(PreviewPriceQuery request, CancellationToken ct)
    {
        var editionId = _idEncryption.Decrypt(request.EditionId);
        if (editionId == Guid.Empty)
            return Error.NotFound(ErrorCodes.InvalidId, "Invalid edition ID.");

        var amount = await _pricingService.PreviewInCurrencyAsync(
            editionId,
            request.Currency,
            request.Type,
            ct
        );

        return amount;
    }
}

// ═══════════════════════════════════════════════════════════════
// GET EXCHANGE RATES
// ═══════════════════════════════════════════════════════════════

public sealed class GetExchangeRatesQueryHandler
    : IQueryHandler<GetExchangeRatesQuery, Dictionary<string, decimal>>
{
    private readonly ICurrencyExchangeService _exchangeService;

    public GetExchangeRatesQueryHandler(ICurrencyExchangeService exchangeService)
    {
        _exchangeService = exchangeService;
    }

    public async Task<Result<Dictionary<string, decimal>>> Handle(
        GetExchangeRatesQuery request,
        CancellationToken ct
    )
    {
        var rates = await _exchangeService.GetAllRatesAsync(request.BaseCurrency);

        // Convert from Currency enum keys to string keys for serialization
        var result = rates.ToDictionary(kvp => kvp.Key.ToString(), kvp => kvp.Value);

        return result;
    }
}

// ═══════════════════════════════════════════════════════════════
// SUBSCRIPTION DASHBOARD
// ═══════════════════════════════════════════════════════════════

public sealed class GetSubscriptionDashboardQueryHandler
    : IQueryHandler<GetSubscriptionDashboardQuery, SubscriptionDashboardResponse>
{
    private readonly ISubscriptionRepository _subscriptionRepo;

    public GetSubscriptionDashboardQueryHandler(ISubscriptionRepository subscriptionRepo)
    {
        _subscriptionRepo = subscriptionRepo;
    }

    public async Task<Result<SubscriptionDashboardResponse>> Handle(
        GetSubscriptionDashboardQuery request,
        CancellationToken ct
    )
    {
        // Get all subscriptions (including historical for trend analysis)
        var allActive = await _subscriptionRepo.GetAllActiveAsync(ct);
        var allHistory = new List<TenantSubscription>(); // TODO: Add GetAllAsync for full history when needed

        var paidActive = allActive.Where(s => s.Status == SubscriptionStatus.Active).ToList();
        var trialing = allActive.Where(s => s.Status == SubscriptionStatus.Trialing).ToList();

        // ── MRR / ARR ──
        decimal mrr = 0m;
        foreach (var sub in paidActive)
        {
            mrr += sub.Type switch
            {
                SubscriptionType.Monthly => sub.TotalAmountUsd,
                SubscriptionType.Yearly => Math.Round(sub.TotalAmountUsd / 12m, 2),
                _ => 0m,
            };
        }

        // ── Expiring soon (30 days) ──
        var thirtyDaysFromNow = DateTime.UtcNow.AddDays(30);
        var expiringSoon = allActive.Count(s =>
            s.EndDate.HasValue
            && s.EndDate.Value <= thirtyDaysFromNow
            && s.EndDate.Value > DateTime.UtcNow
        );

        // ── Revenue by Edition ──
        var revenueByEdition = paidActive
            .GroupBy(s => s.Edition?.Name ?? "Unknown")
            .Select(g => new RevenueByEditionDto(
                EditionName: g.Key,
                AmountUsd: g.Sum(s => s.TotalAmountUsd),
                SubscriptionCount: g.Count()
            ))
            .OrderByDescending(r => r.AmountUsd)
            .ToList();

        // ── Revenue by Currency ──
        var revenueByCurrency = paidActive
            .GroupBy(s => s.Currency)
            .Select(g => new RevenueByCurrencyDto(
                CurrencyCode: g.Key.ToString(),
                TotalInCurrency: g.Sum(s => s.TotalAmount),
                TotalInUsd: g.Sum(s => s.TotalAmountUsd),
                Count: g.Count()
            ))
            .OrderByDescending(r => r.TotalInUsd)
            .ToList();

        // ── Status Distribution ──
        var statusDistribution = allActive
            .GroupBy(s => s.Status)
            .Select(g => new SubscriptionStatusCountDto(Status: g.Key.ToString(), Count: g.Count()))
            .OrderByDescending(s => s.Count)
            .ToList();

        // ── Growth Trend (placeholder — requires historical data query) ──
        var growthTrend = new List<SubscriptionGrowthDto>();

        // ── Trial Conversion Rate ──
        // Simplified: ratio of active subs that were once trials
        decimal trialConversionRate = 0m;

        // ── Churn Rate 30d ──
        decimal churnRate30d = 0m;

        return new SubscriptionDashboardResponse(
            TotalMrrUsd: mrr,
            TotalArrUsd: mrr * 12m,
            TotalActiveSubscriptions: paidActive.Count,
            TrialSubscriptions: trialing.Count,
            ExpiringSoon30d: expiringSoon,
            RevenueByEdition: revenueByEdition,
            RevenueByCurrency: revenueByCurrency,
            GrowthTrend: growthTrend,
            StatusDistribution: statusDistribution,
            TrialConversionRate: trialConversionRate,
            ChurnRate30d: churnRate30d
        );
    }
}
