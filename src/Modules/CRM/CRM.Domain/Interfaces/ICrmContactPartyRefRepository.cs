using System.Linq.Expressions;
using Core.Domain.Abstractions;
using CRM.Domain.Entities;

namespace CRM.Domain.Interfaces;

/// <summary>
/// Repository interface for CRM Contact Party Reference projections.
/// </summary>
public interface ICrmContactPartyRefRepository : IRepository<CrmContactPartyRef, Guid>
{
    Task<CrmContactPartyRef?> GetByPersonPartyIdAsync(Guid personPartyId, CancellationToken ct = default);

    Task<CrmContactPartyRef?> GetByIdWithTrackingAsync(Guid id, CancellationToken ct = default);

    Task<(IReadOnlyList<CrmContactPartyRef> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        Expression<Func<CrmContactPartyRef, bool>>? visibilityFilter = null,
        string? search = null,
        Guid? primaryAccountId = null,
        CancellationToken ct = default);
}
