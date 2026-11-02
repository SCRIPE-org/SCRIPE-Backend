using Core.Domain.Abstractions;
using CRM.Domain.Entities;

namespace CRM.Domain.Interfaces;

/// <summary>
/// Repository interface for CRM Pipelines and stages.
/// Manages tenant default pipeline retrieval and canonical stage configurations.
/// </summary>
public interface ICrmPipelineRepository : IRepository<CrmPipeline, Guid>
{
    /// <summary>
    /// Retrieves the single default commercial pipeline for the ambient tenant including its ordered stages.
    /// </summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Default pipeline aggregate root or null if unseeded.</returns>
    Task<CrmPipeline?> GetDefaultPipelineAsync(CancellationToken ct = default);

    /// <summary>
    /// Retrieves a specific pipeline by unique identifier including its constituent stages.
    /// </summary>
    /// <param name="id">Pipeline identifier.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Pipeline with stages or null if not found.</returns>
    Task<CrmPipeline?> GetByIdWithStagesAsync(Guid id, CancellationToken ct = default);

    /// <summary>
    /// Ensures that the default commercial pipeline exists for the current tenant, seeding it if missing.
    /// </summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Active default commercial pipeline instance.</returns>
    Task<CrmPipeline> EnsureDefaultPipelineAsync(CancellationToken ct = default);
}
