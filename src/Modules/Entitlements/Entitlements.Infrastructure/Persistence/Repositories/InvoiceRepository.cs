using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.RowLevelSecurity;
using Core.Domain.RowLevelSecurity;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Entitlements.Infrastructure.Persistence.Repositories;

/// <summary>
/// EF Core implementation of IInvoiceRepository.
/// </summary>
/// <remarks>
/// <para>
/// <b>Tenant isolation.</b> Every caller-facing read here relies on the global
/// query filter installed by <c>BaseDbContext.ApplyTenantFilters</c>
/// (<c>TenantId == null || TenantId == CurrentTenantId</c>). That filter is the
/// tenant boundary, and it is deliberately absolute: as the base context states,
/// there is no bypass for any admin — a system admin must drill down to reach a
/// tenant's rows.
/// </para>
/// <para>
/// <c>IgnoreQueryFilters()</c> therefore removes the boundary and must never
/// appear on a path reachable from a user request. It survives on exactly three
/// methods below — the Stripe-webhook lookup, the dunning job's overdue sweep,
/// and the global invoice-number sequence — each of which runs in a system
/// context with no authenticated tenant to filter by, and each annotated with why.
/// Previously every read in this class bypassed the filter, which let
/// <c>GET /api/v1/Invoices</c> return every tenant's invoices.
/// </para>
/// </remarks>
public class InvoiceRepository : IInvoiceRepository
{
    private readonly EntitlementsDbContext _db;
    private readonly ITenantInfoResolver? _tenantInfoResolver;
    private readonly IRlsElevationScope? _rlsElevation;

    /// <summary>
    /// Initializes a new instance of <see cref="InvoiceRepository"/>.
    /// </summary>
    /// <param name="db">Entitlements database context.</param>
    /// <param name="tenantInfoResolver">Optional cross-module resolver used to exclude internal tenants from commercial invoice queries.</param>
    /// <param name="rlsElevation">Optional RLS elevation scope used to lift ambient EF tenant filters strictly under authorized cross-tenant scopes.</param>
    public InvoiceRepository(
        EntitlementsDbContext db,
        ITenantInfoResolver? tenantInfoResolver = null,
        IRlsElevationScope? rlsElevation = null
    )
    {
        _db = db;
        _tenantInfoResolver = tenantInfoResolver;
        _rlsElevation = rlsElevation;
    }

    private IQueryable<Invoice> InvoicesQuery() =>
        _rlsElevation?.CurrentReason
            is RlsElevationReason.PlatformCrossTenant
                or RlsElevationReason.WebhookIngress
                or RlsElevationReason.BackgroundJob
            ? _db.Invoices.IgnoreQueryFilters()
            : _db.Invoices;

    /// <summary>
    /// Loads an invoice with its line items and transactions, scoped to the
    /// caller's tenant by the global query filter (or elevated platform scope).
    /// </summary>
    public async Task<Invoice?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        return await InvoicesQuery()
            .Include(i => i.LineItems)
            .Include(i => i.Transactions)
            .FirstOrDefaultAsync(i => i.Id == id && !i.IsDeleted, ct);
    }

    /// <summary>Invoices for a tenant, intersected with the caller's own tenant scope.</summary>
    public async Task<IReadOnlyList<Invoice>> GetByTenantAsync(
        Guid tenantId,
        CancellationToken ct = default
    )
    {
        return await InvoicesQuery()
            .AsNoTracking()
            .Include(i => i.LineItems)
            .Where(i => i.TenantId == tenantId && !i.IsDeleted)
            .OrderByDescending(i => i.CreatedAt)
            .ToListAsync(ct);
    }

    /// <summary>Invoices for a subscription, scoped to the caller's tenant.</summary>
    public async Task<IReadOnlyList<Invoice>> GetBySubscriptionAsync(
        Guid subscriptionId,
        CancellationToken ct = default
    )
    {
        return await InvoicesQuery()
            .AsNoTracking()
            .Include(i => i.LineItems)
            .Where(i => i.SubscriptionId == subscriptionId && !i.IsDeleted)
            .OrderByDescending(i => i.CreatedAt)
            .ToListAsync(ct);
    }

    /// <summary>
    /// Looks an invoice up by its Stripe id.
    /// <para>
    /// SYSTEM PATH — filter bypass is intentional. Stripe webhooks arrive with no
    /// authenticated principal, so <c>CurrentTenantId</c> is null and the global
    /// filter would match nothing. The lookup key is Stripe's own identifier,
    /// which the caller has already authenticated by HMAC signature, so no user
    /// input reaches this query. Do not call it from a request-scoped handler.
    /// </para>
    /// </summary>
    public async Task<Invoice?> GetByStripeInvoiceIdAsync(
        string stripeInvoiceId,
        CancellationToken ct = default
    )
    {
        return await _db
            .Invoices.IgnoreQueryFilters()
            .FirstOrDefaultAsync(i => i.StripeInvoiceId == stripeInvoiceId && !i.IsDeleted, ct);
    }

    /// <summary>Looks an invoice up by its human-readable number, within the caller's tenant.</summary>
    public async Task<Invoice?> GetByInvoiceNumberAsync(
        string invoiceNumber,
        CancellationToken ct = default
    )
    {
        return await InvoicesQuery()
            .FirstOrDefaultAsync(i => i.InvoiceNumber == invoiceNumber && !i.IsDeleted, ct);
    }

    /// <summary>
    /// Overdue invoices across all tenants.
    /// <para>
    /// SYSTEM PATH — filter bypass is intentional. This feeds the dunning job,
    /// which runs on a timer with no authenticated principal and must see every
    /// tenant. It takes no caller input. Never expose it through a controller.
    /// </para>
    /// </summary>
    public async Task<IReadOnlyList<Invoice>> GetOverdueInvoicesAsync(
        DateTime asOfUtc,
        CancellationToken ct = default
    )
    {
        return await _db
            .Invoices.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(i =>
                i.Status == InvoiceStatus.Pending
                && i.DueDate != null
                && i.DueDate < asOfUtc
                && !i.IsDeleted
            )
            .OrderBy(i => i.DueDate)
            .ToListAsync(ct);
    }

    public async Task<int> GetNextSequenceNumberAsync(CancellationToken ct = default)
    {
        // Best-effort pre-save estimate. The REAL atomicity guarantee comes from
        // the database auto-increment on SequenceNumber (IDENTITY/SERIAL/SEQUENCE).
        // After SaveChangesAsync, the DB-assigned SequenceNumber is the authoritative value.
        // Using MAX (not COUNT) prevents gaps when invoices are soft-deleted.
        // SYSTEM PATH — the invoice number sequence is global, and this projects
        // a single integer rather than any tenant's data, so the bypass leaks
        // nothing beyond the platform-wide invoice count.
        var maxSeq = await _db
            .Invoices.IgnoreQueryFilters()
            .Select(i => (int?)i.SequenceNumber)
            .MaxAsync(ct);

        return (maxSeq ?? 0) + 1;
    }

    public async Task<(IReadOnlyList<Invoice> Items, int TotalCount)> GetPagedByTenantAsync(
        Guid? tenantId,
        string? status,
        int page,
        int pageSize,
        CancellationToken ct = default
    )
    {
        PaginationBounds.Normalize(ref page, ref pageSize);
        // The global tenant filter applies unless an authorized PlatformCrossTenant / system
        // elevation scope is active, ensuring tenant callers never see other tenants' invoices.
        var query = InvoicesQuery().AsNoTracking().Where(i => !i.IsDeleted);

        if (tenantId.HasValue)
        {
            query = query.Where(i => i.TenantId == tenantId.Value);
        }
        else if (_tenantInfoResolver != null)
        {
            var internalIds = (await _tenantInfoResolver.GetInternalTenantIdsAsync(ct)).ToList();
            if (internalIds.Count > 0)
                query = query.Where(i => !internalIds.Contains(i.TenantId));
        }

        if (
            !string.IsNullOrWhiteSpace(status)
            && Enum.TryParse<InvoiceStatus>(status, ignoreCase: true, out var statusEnum)
        )
            query = query.Where(i => i.Status == statusEnum);

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(i => i.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, total);
    }

    public async Task AddAsync(Invoice invoice, CancellationToken ct = default)
    {
        await _db.Invoices.AddAsync(invoice, ct);
    }

    public async Task<PaidCommercialRevenueSummary?> GetPaidCommercialRevenueSummaryAsync(
        IReadOnlyCollection<Guid> excludedTenantIds,
        DateTime trendStartUtc,
        CancellationToken ct = default
    )
    {
        var query = InvoicesQuery()
            .AsNoTracking()
            .Where(i => !i.IsDeleted && i.Status == InvoiceStatus.Paid);

        if (excludedTenantIds.Count is > 0 and <= 500)
        {
            query = query.Where(i => !excludedTenantIds.Contains(i.TenantId));
        }

        if (excludedTenantIds.Count <= 500)
        {
            // Single grouped SQL scan across all paid invoices: in-window rows group by month while
            // pre-window rows roll up into (0, 0), giving snapshot consistency between total and monthly sums.
            var groupedRows = await query
                .GroupBy(i => new
                {
                    Year = i.PaidAt.HasValue && i.PaidAt.Value >= trendStartUtc
                        ? i.PaidAt.Value.Year
                        : 0,
                    Month = i.PaidAt.HasValue && i.PaidAt.Value >= trendStartUtc
                        ? i.PaidAt.Value.Month
                        : 0,
                })
                .Select(g => new
                {
                    g.Key.Year,
                    g.Key.Month,
                    Revenue = g.Sum(x => x.Total),
                })
                .ToListAsync(ct);

            var totalRevenue = 0m;
            var monthlyMap = new Dictionary<string, decimal>();
            foreach (var row in groupedRows)
            {
                totalRevenue += row.Revenue;
                if (row.Year > 0 && row.Month > 0)
                {
                    var key = $"{row.Year:D4}-{row.Month:D2}";
                    monthlyMap[key] = row.Revenue;
                }
            }

            return new PaidCommercialRevenueSummary(totalRevenue, monthlyMap);
        }

        var excludedSet = new HashSet<Guid>(excludedTenantIds);
        var projected = await query
            .Select(i => new
            {
                i.TenantId,
                i.Total,
                i.PaidAt,
            })
            .ToListAsync(ct);

        decimal fallbackTotal = 0m;
        var fallbackMonthly = new Dictionary<string, decimal>();
        foreach (var row in projected)
        {
            if (excludedSet.Contains(row.TenantId))
                continue;

            fallbackTotal += row.Total;
            if (row.PaidAt.HasValue && row.PaidAt.Value >= trendStartUtc)
            {
                var key = row.PaidAt.Value.ToString("yyyy-MM");
                fallbackMonthly[key] = fallbackMonthly.GetValueOrDefault(key) + row.Total;
            }
        }

        return new PaidCommercialRevenueSummary(fallbackTotal, fallbackMonthly);
    }
}
