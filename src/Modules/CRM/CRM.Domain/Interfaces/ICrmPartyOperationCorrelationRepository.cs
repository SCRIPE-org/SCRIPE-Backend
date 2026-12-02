using Core.Domain.Abstractions;
using CRM.Domain.Entities;

namespace CRM.Domain.Interfaces;

/// <summary>
/// Repository interface for CRM party operation correlation audits (D1=B recoverable cross-module linkage).
/// </summary>
public interface ICrmPartyOperationCorrelationRepository
    : IRepository<CrmPartyOperationCorrelation, Guid>
{
    Task<IReadOnlyList<CrmPartyOperationCorrelation>> GetByEntityAsync(
        string crmEntityType,
        Guid crmEntityId,
        CancellationToken ct = default
    );

    Task<bool> ExistsAsync(
        string crmEntityType,
        Guid crmEntityId,
        Guid partyId,
        string correlationKind,
        CancellationToken ct = default
    );
}
