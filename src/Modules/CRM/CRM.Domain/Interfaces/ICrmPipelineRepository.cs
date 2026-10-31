using Core.Domain.Abstractions;
using CRM.Domain.Entities;

namespace CRM.Domain.Interfaces;

/// <summary>
/// Repository interface for CRM Pipelines and stages.
/// </summary>
public interface ICrmPipelineRepository : IRepository<CrmPipeline, Guid>
{
    Task<CrmPipeline?> GetDefaultPipelineAsync(CancellationToken ct = default);
    Task<CrmPipeline?> GetByIdWithStagesAsync(Guid id, CancellationToken ct = default);
    Task<CrmPipeline> EnsureDefaultPipelineAsync(CancellationToken ct = default);
}
