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

    /// <summary>
    /// Idempotently seeds the canonical Deal and Lead workflow pipeline catalog for the specified tenant.
    /// </summary>
    Task EnsureSeedCatalogAsync(Guid tenantId, CancellationToken ct = default) =>
        Task.CompletedTask;

    /// <summary>
    /// Retrieves all pipelines (Deal and Lead) for the current tenant with stages, transitions, and rules.
    /// </summary>
    async Task<IReadOnlyList<CrmPipeline>> GetAllPipelinesAsync(CancellationToken ct = default)
    {
        var def = await GetDefaultPipelineAsync(ct);
        return def != null ? new[] { def } : Array.Empty<CrmPipeline>();
    }

    /// <summary>
    /// Retrieves the active default pipeline for the specified entity type ("deal" or "lead").
    /// </summary>
    Task<CrmPipeline?> GetActivePipelineAsync(string entityType, CancellationToken ct = default) =>
        GetDefaultPipelineAsync(ct);

    /// <summary>
    /// Retrieves a pipeline by its logical key (code) with stages, transitions, and rules.
    /// </summary>
    Task<CrmPipeline?> GetByKeyWithStagesAsync(string key, CancellationToken ct = default) =>
        GetDefaultPipelineAsync(ct);

    /// <summary>
    /// Retrieves the tracked default commercial pipeline for command mutations.
    /// </summary>
    Task<CrmPipeline?> GetDefaultPipelineWithTrackingAsync(CancellationToken ct = default) =>
        GetDefaultPipelineAsync(ct);

    /// <summary>
    /// Retrieves a tracked pipeline by ID with stages, transitions, and rules for command mutations.
    /// </summary>
    Task<CrmPipeline?> GetByIdWithStagesTrackingAsync(Guid id, CancellationToken ct = default) =>
        GetByIdWithStagesAsync(id, ct);

    /// <summary>
    /// Retrieves a tracked pipeline by key with stages, transitions, and rules for command mutations.
    /// </summary>
    Task<CrmPipeline?> GetByKeyWithStagesTrackingAsync(
        string key,
        CancellationToken ct = default
    ) => GetByKeyWithStagesAsync(key, ct);

    /// <summary>
    /// Atomically migrates all Deal or Lead records currently in oldStageKey to replacementStage.
    /// </summary>
    Task<int> ReplaceStageInRecordsAsync(
        string entityType,
        string oldStageKey,
        CrmPipelineStage replacementStage,
        CancellationToken ct = default
    ) => Task.FromResult(0);
}
