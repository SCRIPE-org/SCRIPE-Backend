using System.Linq.Expressions;
using Core.Domain.Abstractions;
using CRM.Domain.Entities;

namespace CRM.Domain.Interfaces;

/// <summary>
/// Repository interface for CRM Account Party Reference projections.
/// </summary>
public interface ICrmAccountPartyRefRepository : IRepository<CrmAccountPartyRef, Guid>
{
    Task<CrmAccountPartyRef?> GetByPartyIdAsync(Guid partyId, CancellationToken ct = default);

    Task<CrmAccountPartyRef?> GetByIdWithTrackingAsync(Guid id, CancellationToken ct = default);

    Task<(IReadOnlyList<CrmAccountPartyRef> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        Expression<Func<CrmAccountPartyRef, bool>>? visibilityFilter = null,
        string? search = null,
        string? tierCode = null,
        CancellationToken ct = default);
}
