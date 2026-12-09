using Core.Infrastructure.Persistence;
using Finance.Domain.Entities;
using Finance.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Finance.Infrastructure.Persistence.Repositories;

/// <summary>
/// Persistence repository for <see cref="CustomerInvoice"/> enforcing soft-delete filtering and
/// multi-coordinate operational scope boundaries.
/// </summary>
public sealed partial class CustomerInvoiceRepository
    : Repository<CustomerInvoice, Guid>,
        ICustomerInvoiceRepository
{
    private readonly FinanceDbContext _financeContext;

    public CustomerInvoiceRepository(FinanceDbContext context)
        : base(context)
    {
        _financeContext = context;
    }

    public Task<bool> InvoiceNumberExistsAsync(
        string invoiceNumber,
        CancellationToken ct = default
    ) => AsNoTracking().AnyAsync(e => e.InvoiceNumber == invoiceNumber, ct);

    public Task<CustomerInvoice?> GetByReservationIdAsync(
        Guid reservationId,
        CancellationToken ct = default
    ) => AsQueryable().FirstOrDefaultAsync(e => e.ReservationId == reservationId, ct);

    public Task<CustomerInvoice?> GetByReservationIdForTenantAsync(
        Guid tenantId,
        Guid reservationId,
        CancellationToken ct = default
    ) =>
        AsQueryableIgnoreFilters()
            .FirstOrDefaultAsync(
                e => !e.IsDeleted && e.TenantId == tenantId && e.ReservationId == reservationId,
                ct
            );

    public Task<CustomerInvoice?> GetBySourceReferenceAsync(
        Guid tenantId,
        string sourceReference,
        CancellationToken ct = default
    ) =>
        AsQueryableIgnoreFilters()
            .FirstOrDefaultAsync(
                e => !e.IsDeleted && e.TenantId == tenantId && e.SourceReference == sourceReference,
                ct
            );

    public Task<CustomerInvoice?> GetByInvoiceNumberAsync(
        Guid tenantId,
        string invoiceNumber,
        CancellationToken ct = default
    ) =>
        AsQueryableIgnoreFilters()
            .FirstOrDefaultAsync(
                e => !e.IsDeleted && e.TenantId == tenantId && e.InvoiceNumber == invoiceNumber,
                ct
            );

    public async Task<IReadOnlyList<CustomerInvoice>> GetBySourceReferencesAsync(
        Guid tenantId,
        IReadOnlyCollection<string> sourceReferences,
        CancellationToken ct = default
    )
    {
        if (sourceReferences.Count == 0)
            return Array.Empty<CustomerInvoice>();

        return await AsQueryableIgnoreFilters()
            .Where(e =>
                !e.IsDeleted
                && e.TenantId == tenantId
                && sourceReferences.Contains(e.SourceReference)
            )
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<Guid>> GetDistinctFacilityResourceProfileIdsAsync(
        CancellationToken ct = default
    ) =>
        await AsNoTracking()
            .Where(e => e.FacilityResourceProfileId.HasValue)
            .Select(e => e.FacilityResourceProfileId!.Value)
            .Distinct()
            .ToListAsync(ct);

    public async Task<FinanceScopeCandidates> GetDistinctScopeCandidatesAsync(
        CancellationToken ct = default
    )
    {
        var invoiceRows = await AsNoTracking()
            .Where(e =>
                !e.IsDeleted
                && (
                    e.BranchId.HasValue
                    || e.DepartmentId.HasValue
                    || e.SiteId.HasValue
                    || e.FacilityResourceProfileId.HasValue
                )
            )
            .Select(e => new
            {
                e.BranchId,
                e.DepartmentId,
                e.SiteId,
                e.FacilityResourceProfileId,
                e.SchedulableResourceId,
            })
            .Distinct()
            .ToListAsync(ct);

        var lineRows = await _financeContext
            .CustomerInvoiceLines.AsNoTracking()
            .Where(l =>
                !l.IsDeleted
                && (
                    l.BranchId.HasValue
                    || l.DepartmentId.HasValue
                    || l.SiteId.HasValue
                    || l.FacilityResourceProfileId.HasValue
                )
            )
            .Select(l => new
            {
                l.BranchId,
                l.DepartmentId,
                l.SiteId,
                l.FacilityResourceProfileId,
            })
            .Distinct()
            .ToListAsync(ct);

        var branches = new HashSet<Guid>();
        var depts = new HashSet<Guid>();
        var sites = new HashSet<Guid>();
        var profiles = new HashSet<(Guid, Guid)>();

        foreach (var r in invoiceRows)
        {
            if (r.BranchId is { } b && b != Guid.Empty)
                branches.Add(b);
            if (r.DepartmentId is { } d && d != Guid.Empty)
                depts.Add(d);
            if (r.SiteId is { } s && s != Guid.Empty)
                sites.Add(s);
            if (r.FacilityResourceProfileId is { } p && p != Guid.Empty)
                profiles.Add((p, r.SchedulableResourceId ?? Guid.Empty));
        }

        foreach (var l in lineRows)
        {
            if (l.BranchId is { } b && b != Guid.Empty)
                branches.Add(b);
            if (l.DepartmentId is { } d && d != Guid.Empty)
                depts.Add(d);
            if (l.SiteId is { } s && s != Guid.Empty)
                sites.Add(s);
            if (l.FacilityResourceProfileId is { } p && p != Guid.Empty)
                profiles.Add((p, Guid.Empty));
        }

        return new FinanceScopeCandidates(
            branches.ToArray(),
            depts.ToArray(),
            sites.ToArray(),
            profiles.ToArray()
        );
    }
}
