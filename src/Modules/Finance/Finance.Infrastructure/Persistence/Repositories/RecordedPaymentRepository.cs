using Core.Infrastructure.Persistence;
using Finance.Domain.Entities;
using Finance.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Finance.Infrastructure.Persistence.Repositories;

/// <summary>
/// Persistence repository for <see cref="RecordedPayment"/> enforcing multi-coordinate
/// operational scope boundaries.
/// </summary>
public sealed partial class RecordedPaymentRepository
    : Repository<RecordedPayment, Guid>,
        IRecordedPaymentRepository
{
    public RecordedPaymentRepository(FinanceDbContext context)
        : base(context) { }

    public Task<bool> PaymentNumberExistsAsync(
        string paymentNumber,
        CancellationToken ct = default
    ) => AsNoTracking().AnyAsync(e => e.PaymentNumber == paymentNumber, ct);

    public Task<RecordedPayment?> GetByIdempotencyKeyAsync(
        string idempotencyKey,
        CancellationToken ct = default
    ) => AsNoTracking().FirstOrDefaultAsync(e => e.IdempotencyKey == idempotencyKey, ct);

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
        var rows = await AsNoTracking()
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

        var branches = new HashSet<Guid>();
        var depts = new HashSet<Guid>();
        var sites = new HashSet<Guid>();
        var profiles = new HashSet<(Guid, Guid)>();

        foreach (var r in rows)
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

        return new FinanceScopeCandidates(
            branches.ToArray(),
            depts.ToArray(),
            sites.ToArray(),
            profiles.ToArray()
        );
    }
}
