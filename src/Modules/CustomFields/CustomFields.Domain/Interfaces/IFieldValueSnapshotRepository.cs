using Core.Domain.Abstractions;
using CustomFields.Domain.Entities;

namespace CustomFields.Domain.Interfaces;

/// <summary>
/// Repository for the P-9 prior-value store.
///
/// <para>
/// Two operations, and there is deliberately no third. Nothing here reads a snapshot by tenant, by
/// field, or by anything a user could supply -- the only read is "every snapshot from one job run",
/// which is the rollback. See <see cref="FieldValueSnapshot"/> for why a general read path over this
/// table would be a liability rather than a feature.
/// </para>
/// </summary>
public interface IFieldValueSnapshotRepository : IRepository<FieldValueSnapshot, Guid>
{
    /// <summary>
    /// Every snapshot taken by one job run, across all tenants.
    ///
    /// <para>
    /// Cross-tenant by necessity, not by convenience: a job runs with no tenant context, so the ambient
    /// filter would admit only null-tenant rows and a rollback reading through it would silently
    /// restore nothing for every real tenant. What makes that safe is that no caller-facing path
    /// reaches this method -- the rollback command is the only consumer.
    /// </para>
    /// </summary>
    Task<IReadOnlyList<FieldValueSnapshot>> GetByJobRunIgnoringTenantAsync(
        Guid jobRunId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Snapshots whose retention window has closed, oldest first, capped at <paramref name="take"/>.
    /// Consumed by the purge job. Capped so one purge run cannot load an unbounded backlog into memory.
    /// </summary>
    Task<IReadOnlyList<FieldValueSnapshot>> GetExpiredIgnoringTenantAsync(
        DateTime asOfUtc,
        int take,
        CancellationToken ct = default
    );

    Task<int> ExpireRunsForFieldIgnoringTenantAsync(
        Guid fieldDefinitionId,
        Guid activeJobRunId,
        DateTime utcNow,
        CancellationToken ct = default
    );

    Task<bool> HasNewerRunForFieldIgnoringTenantAsync(
        Guid fieldDefinitionId,
        Guid jobRunId,
        DateTime asOfCapturedAtUtc,
        CancellationToken ct = default
    );
}
