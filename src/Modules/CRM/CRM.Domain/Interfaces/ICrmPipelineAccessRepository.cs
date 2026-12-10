using CRM.Domain.Entities;

namespace CRM.Domain.Interfaces;

/// <summary>
/// Repository for tenant-scoped CRM Pipeline ACL entries (<see cref="CrmPipelineAccess"/>).
/// </summary>
public interface ICrmPipelineAccessRepository
{
    Task<IReadOnlyList<CrmPipelineAccess>> GetByPipelineAsync(
        Guid tenantId,
        Guid pipelineId,
        CancellationToken ct = default
    );

    Task<CrmPipelineAccess?> GetByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default);

    Task<CrmPipelineAccess?> FindActiveEntryAsync(
        Guid tenantId,
        Guid pipelineId,
        string principalKind,
        Guid principalId,
        CancellationToken ct = default
    );

    Task AddAsync(CrmPipelineAccess entry, CancellationToken ct = default);
}
