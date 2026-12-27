using Core.Domain.Abstractions;
using CRM.Domain.Entities;

namespace CRM.Domain.Interfaces;

/// <summary>
/// Repository interface for CRM contact operation correlation audits (D1=B recoverable cross-module linkage).
/// </summary>
public interface ICrmContactOperationCorrelationRepository
    : IRepository<CrmContactOperationCorrelation, Guid>
{
    Task<IReadOnlyList<CrmContactOperationCorrelation>> GetByEntityAsync(
        string crmEntityType,
        Guid crmEntityId,
        CancellationToken ct = default
    );

    Task<bool> ExistsAsync(
        string crmEntityType,
        Guid crmEntityId,
        Guid canonicalContactId,
        string correlationKind,
        CancellationToken ct = default
    );
}
