using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Messaging;
using Core.Domain.Enums;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries;
using Entitlements.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Entitlements.Infrastructure.Persistence;

// ═══════════════════════════════════════════════════════════════
// Invoice Query Handlers
// ═══════════════════════════════════════════════════════════════

public sealed class GetInvoicesQueryHandler
    : IQueryHandler<GetInvoicesQuery, PagedResult<InvoiceListResponse>>
{
    private readonly EntitlementsDbContext _db;

    public GetInvoicesQueryHandler(EntitlementsDbContext db) => _db = db;

    public async Task<Result<PagedResult<InvoiceListResponse>>> Handle(
        GetInvoicesQuery request, CancellationToken ct)
    {
        var query = _db.Invoices.AsNoTracking().AsQueryable();

        if (!string.IsNullOrEmpty(request.TenantId) && Guid.TryParse(request.TenantId, out var tenantId))
            query = query.Where(i => i.TenantId == tenantId);

        if (!string.IsNullOrEmpty(request.Status) && Enum.TryParse<InvoiceStatus>(request.Status, true, out var status))
            query = query.Where(i => i.Status == status);

        if (!string.IsNullOrEmpty(request.Scope) && Enum.TryParse<InvoiceScope>(request.Scope, true, out var scope))
            query = query.Where(i => i.Scope == scope);

        var totalCount = await query.CountAsync(ct);

        var items = await query
            .OrderByDescending(i => i.InvoiceDate)
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(i => new InvoiceListResponse(
                i.Id.ToString(),
                i.TenantId.ToString(),
                i.InvoiceNumber,
                i.Source.ToString(),
                i.Status.ToString(),
                i.InvoiceDate,
                i.DueDate,
                i.Currency.ToString(),
                i.TotalAmount,
                i.PaidAt,
                i.CreatedAt))
            .ToListAsync(ct);

        return new PagedResult<InvoiceListResponse>(items, totalCount, request.Page, request.PageSize);
    }
}

public sealed class GetInvoiceByIdQueryHandler
    : IQueryHandler<GetInvoiceByIdQuery, InvoiceResponse>
{
    private readonly EntitlementsDbContext _db;

    public GetInvoiceByIdQueryHandler(EntitlementsDbContext db) => _db = db;

    public async Task<Result<InvoiceResponse>> Handle(
        GetInvoiceByIdQuery request, CancellationToken ct)
    {
        if (!Guid.TryParse(request.Id, out var invoiceId))
            return Error.Validation("Invalid invoice ID");

        var invoice = await _db.Invoices
            .AsNoTracking()
            .Include(i => i.LineItems)
            .FirstOrDefaultAsync(i => i.Id == invoiceId, ct);

        if (invoice == null)
            return Error.NotFound("Invoice not found");

        var lineItems = invoice.LineItems.Select(li => new InvoiceLineItemResponse(
            li.Id.ToString(),
            li.Description,
            li.Quantity,
            li.UnitPrice,
            li.TotalPrice,
            li.EditionName,
            li.PlanName)).ToList();

        return new InvoiceResponse(
            invoice.Id.ToString(),
            invoice.TenantId.ToString(),
            invoice.InvoiceNumber,
            invoice.Source.ToString(),
            invoice.Status.ToString(),
            invoice.InvoiceDate,
            invoice.DueDate,
            invoice.Currency.ToString(),
            invoice.Subtotal,
            invoice.TaxAmount,
            invoice.TotalAmount,
            invoice.PaidAmount,
            invoice.PaidAt,
            invoice.StripeInvoiceId,
            invoice.StripeHostedUrl,
            invoice.StripePdfUrl,
            invoice.Notes,
            invoice.CreatedAt,
            lineItems);
    }
}

// ═══════════════════════════════════════════════════════════════
// Tenant Plan Query Handlers
// ═══════════════════════════════════════════════════════════════

public sealed class GetTenantPlansQueryHandler
    : IQueryHandler<GetTenantPlansQuery, List<TenantPlanListResponse>>
{
    private readonly EntitlementsDbContext _db;

    public GetTenantPlansQueryHandler(EntitlementsDbContext db) => _db = db;

    public async Task<Result<List<TenantPlanListResponse>>> Handle(
        GetTenantPlansQuery request, CancellationToken ct)
    {
        if (!Guid.TryParse(request.TenantId, out var tenantId))
            return Error.Validation("Invalid tenant ID");

        var query = _db.TenantPlans.AsNoTracking()
            .Where(p => p.TenantId == tenantId);

        if (!request.IncludeInactive)
            query = query.Where(p => p.IsActive);

        var plans = await query
            .OrderBy(p => p.SortOrder)
            .Select(p => new TenantPlanListResponse(
                p.Id.ToString(),
                p.TenantId.ToString(),
                p.Name,
                p.Price,
                p.Currency.ToString(),
                p.BillingCycle.ToString(),
                p.IsActive,
                p.IsDefault,
                p.PaymentMode.ToString(),
                p.Subscriptions.Count(s => s.Status == SubscriptionStatus.Active),
                p.CreatedAt))
            .ToListAsync(ct);

        return plans;
    }
}

public sealed class GetTenantPlanByIdQueryHandler
    : IQueryHandler<GetTenantPlanByIdQuery, TenantPlanResponse>
{
    private readonly EntitlementsDbContext _db;

    public GetTenantPlanByIdQueryHandler(EntitlementsDbContext db) => _db = db;

    public async Task<Result<TenantPlanResponse>> Handle(
        GetTenantPlanByIdQuery request, CancellationToken ct)
    {
        if (!Guid.TryParse(request.Id, out var planId))
            return Error.Validation("Invalid plan ID");

        var plan = await _db.TenantPlans
            .AsNoTracking()
            .Include(p => p.Features)
            .Include(p => p.Subscriptions)
            .FirstOrDefaultAsync(p => p.Id == planId, ct);

        if (plan == null)
            return Error.NotFound("Plan not found");

        var features = plan.Features.Select(f => new TenantPlanFeatureResponse(
            f.Id.ToString(), f.FeatureKey, f.Value, f.IsIncluded, null)).ToList();

        return new TenantPlanResponse(
            plan.Id.ToString(),
            plan.TenantId.ToString(),
            plan.Name,
            plan.Description,
            plan.Price,
            plan.Currency.ToString(),
            plan.BillingCycle.ToString(),
            plan.IsActive,
            plan.IsDefault,
            plan.SortOrder,
            plan.PaymentMode.ToString(),
            plan.StripeProductId,
            plan.StripePriceId,
            plan.TrialDays,
            plan.Subscriptions.Count(s => s.Status == SubscriptionStatus.Active),
            plan.CreatedAt,
            features);
    }
}

public sealed class GetPublicPlansQueryHandler
    : IQueryHandler<GetPublicPlansQuery, List<TenantPlanListResponse>>
{
    private readonly EntitlementsDbContext _db;

    public GetPublicPlansQueryHandler(EntitlementsDbContext db) => _db = db;

    public async Task<Result<List<TenantPlanListResponse>>> Handle(
        GetPublicPlansQuery request, CancellationToken ct)
    {
        if (!Guid.TryParse(request.TenantId, out var tenantId))
            return Error.Validation("Invalid tenant ID");

        var plans = await _db.TenantPlans.AsNoTracking()
            .Where(p => p.TenantId == tenantId && p.IsActive)
            .OrderBy(p => p.SortOrder)
            .Select(p => new TenantPlanListResponse(
                p.Id.ToString(),
                p.TenantId.ToString(),
                p.Name,
                p.Price,
                p.Currency.ToString(),
                p.BillingCycle.ToString(),
                p.IsActive,
                p.IsDefault,
                p.PaymentMode.ToString(),
                0, // Don't expose subscriber counts publicly
                p.CreatedAt))
            .ToListAsync(ct);

        return plans;
    }
}

// ═══════════════════════════════════════════════════════════════
// User Subscription Query Handlers
// ═══════════════════════════════════════════════════════════════

public sealed class GetUserSubscriptionsQueryHandler
    : IQueryHandler<GetUserSubscriptionsQuery, PagedResult<UserSubscriptionListResponse>>
{
    private readonly EntitlementsDbContext _db;

    public GetUserSubscriptionsQueryHandler(EntitlementsDbContext db) => _db = db;

    public async Task<Result<PagedResult<UserSubscriptionListResponse>>> Handle(
        GetUserSubscriptionsQuery request, CancellationToken ct)
    {
        if (!Guid.TryParse(request.TenantId, out var tenantId))
            return Error.Validation("Invalid tenant ID");

        var query = _db.UserSubscriptions.AsNoTracking()
            .Where(s => s.TenantId == tenantId);

        if (!string.IsNullOrEmpty(request.UserId) && Guid.TryParse(request.UserId, out var userId))
            query = query.Where(s => s.UserId == userId);

        if (!string.IsNullOrEmpty(request.Status) && Enum.TryParse<SubscriptionStatus>(request.Status, true, out var status))
            query = query.Where(s => s.Status == status);

        var totalCount = await query.CountAsync(ct);

        var items = await query
            .OrderByDescending(s => s.StartDate)
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(s => new UserSubscriptionListResponse(
                s.Id.ToString(),
                s.UserId.ToString(),
                s.TenantPlan.Name,
                s.Status.ToString(),
                s.StartDate,
                s.EndDate,
                s.CreatedAt))
            .ToListAsync(ct);

        return new PagedResult<UserSubscriptionListResponse>(items, totalCount, request.Page, request.PageSize);
    }
}

public sealed class GetUserActiveSubscriptionQueryHandler
    : IQueryHandler<GetUserActiveSubscriptionQuery, UserSubscriptionResponse?>
{
    private readonly EntitlementsDbContext _db;

    public GetUserActiveSubscriptionQueryHandler(EntitlementsDbContext db) => _db = db;

    public async Task<Result<UserSubscriptionResponse?>> Handle(
        GetUserActiveSubscriptionQuery request, CancellationToken ct)
    {
        if (!Guid.TryParse(request.TenantId, out var tenantId) ||
            !Guid.TryParse(request.UserId, out var userId))
            return Error.Validation("Invalid tenant or user ID");

        var sub = await _db.UserSubscriptions.AsNoTracking()
            .Include(s => s.TenantPlan)
            .FirstOrDefaultAsync(s =>
                s.TenantId == tenantId && s.UserId == userId &&
                s.Status == SubscriptionStatus.Active, ct);

        if (sub == null)
            return Result.Success<UserSubscriptionResponse?>(null);

        return new UserSubscriptionResponse(
            sub.Id.ToString(),
            sub.TenantId.ToString(),
            sub.UserId.ToString(),
            sub.TenantPlanId.ToString(),
            sub.TenantPlan.Name,
            sub.Status.ToString(),
            sub.AssignedBy,
            sub.StartDate,
            sub.EndDate,
            sub.TrialEndsAt,
            sub.StripeSubscriptionId,
            sub.CreatedAt);
    }
}

// ═══════════════════════════════════════════════════════════════
// Payment Configuration Query Handler
// ═══════════════════════════════════════════════════════════════

public sealed class GetTenantPaymentConfigQueryHandler
    : IQueryHandler<GetTenantPaymentConfigQuery, TenantPaymentConfigResponse?>
{
    private readonly EntitlementsDbContext _db;

    public GetTenantPaymentConfigQueryHandler(EntitlementsDbContext db) => _db = db;

    public async Task<Result<TenantPaymentConfigResponse?>> Handle(
        GetTenantPaymentConfigQuery request, CancellationToken ct)
    {
        if (!Guid.TryParse(request.TenantId, out var tenantId))
            return Error.Validation("Invalid tenant ID");

        var config = await _db.TenantPaymentConfigurations
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.TenantId == tenantId, ct);

        if (config == null)
            return Result.Success<TenantPaymentConfigResponse?>(null);

        return new TenantPaymentConfigResponse(
            config.Id.ToString(),
            config.TenantId.ToString(),
            config.Mode.ToString(),
            config.StripeConnectedAccountId,
            config.ConnectedAccountStatus == ConnectedAccountStatus.Active,
            config.OnboardingCompletedAt,
            config.CommissionPercent,
            config.CommissionFixed,
            config.PayoutsEnabled,
            null, // DefaultCurrency resolved at plan level
            config.CreatedAt);
    }
}

// ═══════════════════════════════════════════════════════════════
// Revenue Analytics Query Handler
// ═══════════════════════════════════════════════════════════════

public sealed class GetRevenueSummaryQueryHandler
    : IQueryHandler<GetRevenueSummaryQuery, RevenueSummaryResponse>
{
    private readonly EntitlementsDbContext _db;

    public GetRevenueSummaryQueryHandler(EntitlementsDbContext db) => _db = db;

    public async Task<Result<RevenueSummaryResponse>> Handle(
        GetRevenueSummaryQuery request, CancellationToken ct)
    {
        var query = _db.PlatformRevenueRecords.AsNoTracking().AsQueryable();

        if (request.From.HasValue)
            query = query.Where(r => r.TransactionDate >= request.From.Value);
        if (request.To.HasValue)
            query = query.Where(r => r.TransactionDate <= request.To.Value);

        var totalGross = await query.SumAsync(r => r.GrossAmount, ct);
        var totalFees = await query.SumAsync(r => r.PlatformFeeAmount, ct);
        var totalNet = await query.SumAsync(r => r.NetToTenant, ct);
        var totalTx = await query.CountAsync(ct);

        // Step 1: Server-side GroupBy with anonymous types (EF Core translatable)
        var tenantGroups = await query
            .GroupBy(r => r.TenantId)
            .Select(g => new
            {
                TenantId = g.Key,
                GrossAmount = g.Sum(r => r.GrossAmount),
                PlatformFeeAmount = g.Sum(r => r.PlatformFeeAmount),
                NetToTenant = g.Sum(r => r.NetToTenant),
                TransactionCount = g.Count()
            })
            .OrderByDescending(g => g.GrossAmount)
            .Take(10)
            .ToListAsync(ct);

        // Step 2: In-memory projection to DTO (ToString() runs client-side)
        var topTenants = tenantGroups.Select(g => new RevenueByTenantResponse(
            g.TenantId.ToString(),
            "", // TenantName would need join to Identity
            g.GrossAmount,
            g.PlatformFeeAmount,
            g.NetToTenant,
            g.TransactionCount)).ToList();

        return new RevenueSummaryResponse(
            totalGross, totalFees, totalNet, totalTx, "USD", topTenants);
    }
}

// ═══════════════════════════════════════════════════════════════
// Module Feature Definition Query Handler
// ═══════════════════════════════════════════════════════════════

public sealed class GetModuleFeatureDefinitionsQueryHandler
    : IQueryHandler<GetModuleFeatureDefinitionsQuery, List<ModuleFeatureDefinitionResponse>>
{
    private readonly EntitlementsDbContext _db;

    public GetModuleFeatureDefinitionsQueryHandler(EntitlementsDbContext db) => _db = db;

    public async Task<Result<List<ModuleFeatureDefinitionResponse>>> Handle(
        GetModuleFeatureDefinitionsQuery request, CancellationToken ct)
    {
        var query = _db.ModuleFeatureDefinitions.AsNoTracking().AsQueryable();

        if (!string.IsNullOrEmpty(request.ModuleName))
            query = query.Where(f => f.Module == request.ModuleName);

        var features = await query
            .OrderBy(f => f.Module)
            .ThenBy(f => f.SortOrder)
            .Select(f => new ModuleFeatureDefinitionResponse(
                f.Id.ToString(),
                f.Key,
                f.Module,
                f.DisplayNameEn,
                f.DisplayNameAr,
                f.Type.ToString(),
                f.DefaultValue,
                f.DescriptionEn,
                f.IsEnforceable,
                null, // Category not stored on entity
                f.SortOrder))
            .ToListAsync(ct);

        return features;
    }
}

// ═══════════════════════════════════════════════════════════════
// Usage Dashboard Query Handler (Gap 2.13)
// ═══════════════════════════════════════════════════════════════

public sealed class GetTenantUsageDashboardQueryHandler
    : IQueryHandler<GetTenantUsageDashboardQuery, TenantUsageDashboardResponse>
{
    private readonly EntitlementsDbContext _db;
    private readonly IIdEncryptionService _enc;

    public GetTenantUsageDashboardQueryHandler(
        EntitlementsDbContext db, IIdEncryptionService enc)
    {
        _db = db;
        _enc = enc;
    }

    public async Task<Result<TenantUsageDashboardResponse>> Handle(
        GetTenantUsageDashboardQuery request, CancellationToken ct)
    {
        var tenantId = _enc.Decrypt(request.TenantId);
        var since = DateTime.UtcNow.AddDays(-request.Days);

        // ── 1. Subscription summary ──
        var subscriptions = await _db.UserSubscriptions
            .AsNoTracking()
            .Where(s => s.TenantId == tenantId)
            .ToListAsync(ct);

        var totalUsers = subscriptions.Select(s => s.UserId).Distinct().Count();
        var activeSubscriptions = subscriptions.Count(s =>
            s.Status == Entitlements.Domain.Entities.SubscriptionStatus.Active);
        var trialUsers = subscriptions.Count(s =>
            s.Status == Entitlements.Domain.Entities.SubscriptionStatus.Trialing);
        var churned = subscriptions.Count(s =>
            s.Status == Entitlements.Domain.Entities.SubscriptionStatus.Canceled
            && s.ModifiedAt >= since);
        var churnRate = totalUsers > 0
            ? Math.Round(churned * 100.0 / totalUsers, 1)
            : 0;

        // ── 2. Plan distribution pie chart ──
        var planGroups = subscriptions
            .GroupBy(s => s.TenantPlanId)
            .ToList();

        var plans = await _db.TenantPlans
            .AsNoTracking()
            .Where(p => p.TenantId == tenantId)
            .ToListAsync(ct);

        var planLookup = plans.ToDictionary(p => p.Id, p => p.Name);
        var planDistribution = planGroups
            .Select(g => new PlanDistributionItem(
                _enc.Encrypt(g.Key),
                planLookup.GetValueOrDefault(g.Key, "Unknown"),
                g.Count(),
                totalUsers > 0 ? Math.Round(g.Count() * 100.0 / totalUsers, 1) : 0))
            .OrderByDescending(p => p.UserCount)
            .ToList();

        // ── 3. Feature usage vs quota bars ──
        var usageRecords = await _db.UsageRecords
            .AsNoTracking()
            .Where(u => u.TenantId == tenantId && u.PeriodStart >= since)
            .GroupBy(u => u.FeatureKey)
            .Select(g => new { FeatureKey = g.Key, Total = g.Sum(u => u.Quantity) })
            .ToListAsync(ct);

        var featureDefinitions = await _db.ModuleFeatureDefinitions
            .AsNoTracking()
            .ToListAsync(ct);

        var featureLookup = featureDefinitions.ToDictionary(f => f.Key, f => f);

        var featureUsage = usageRecords
            .Select(u =>
            {
                var def = featureLookup.GetValueOrDefault(u.FeatureKey);
                long? quota = null;
                if (def != null && long.TryParse(def.DefaultValue, out var q))
                    quota = q;

                return new FeatureUsageItem(
                    u.FeatureKey,
                    def?.DisplayNameEn ?? u.FeatureKey,
                    u.Total,
                    quota,
                    quota.HasValue && quota.Value > 0
                        ? Math.Round(u.Total * 100.0 / quota.Value, 1)
                        : 0);
            })
            .OrderByDescending(f => f.UsagePercent)
            .Take(10)
            .ToList();

        // ── 4. Top users by usage ──
        var topUsers = await _db.UsageRecords
            .AsNoTracking()
            .Where(u => u.TenantId == tenantId && u.UserId != null && u.PeriodStart >= since)
            .GroupBy(u => u.UserId!)
            .Select(g => new
            {
                UserId = g.Key,
                TotalUsage = g.Sum(u => u.Quantity),
                TopFeature = g.OrderByDescending(u => u.Quantity).First().FeatureKey,
            })
            .OrderByDescending(u => u.TotalUsage)
            .Take(10)
            .ToListAsync(ct);

        var topUserItems = topUsers
            .Where(u => u.UserId.HasValue)
            .Select(u => new TopUserUsageItem(
                _enc.Encrypt(u.UserId!.Value),
                null, null,
                u.TotalUsage,
                u.TopFeature))
            .ToList();

        return new TenantUsageDashboardResponse(
            totalUsers, activeSubscriptions, trialUsers,
            churned, churnRate,
            planDistribution, featureUsage, topUserItems);
    }
}
