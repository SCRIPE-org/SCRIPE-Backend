using Compliance.Domain.Entities;
using Compliance.Domain.Interfaces;
using Compliance.Infrastructure.Persistence;
using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.Persistence;
using Core.Infrastructure.RowLevelSecurity;
using Microsoft.EntityFrameworkCore;

namespace Compliance.Infrastructure.Persistence.Repositories;

/// <summary>
/// Repository managing data retention policies, regulatory minimum/maximum bounds,
/// and automated enforcement schedules across tenant scopes.
/// </summary>
/// <param name="context">The compliance module database context.</param>
/// <summary>
/// Represents the RetentionPolicyRepository type.
/// </summary>
public class RetentionPolicyRepository(ComplianceDbContext context)
    : Repository<RetentionPolicy, Guid>(context),
        IRetentionPolicyRepository
{
    /// <summary>
    /// Retrieves tenant retention policies that have reached or passed their scheduled evaluation timestamp.
    /// Excludes global templates and deleted policies. Ignores ambient tenant filters for background worker execution.
    /// </summary>
    /// <param name="batchSize">Maximum number of policies to retrieve for evaluation.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Batch of retention policies due for enforcement evaluation.</returns>
    public async Task<List<RetentionPolicy>> GetDueForEvaluationAsync(
        int batchSize,
        CancellationToken ct = default
    )
    {
        using var rlsScope = RlsElevationScope.BeginAmbient(
            RlsElevationReason.BackgroundJob,
            "RetentionPolicyRepository.GetDueForEvaluation"
        );
        return await AsNoTrackingIgnoreFilters()
            .Where(p =>
                p.TenantId != null
                && p.IsActive
                && !p.IsDeleted
                && p.NextEvaluationAt <= DateTime.UtcNow
            )
            .OrderBy(p => p.NextEvaluationAt)
            .Take(batchSize)
            .ToListAsync(ct);
    }

    /// <summary>
    /// Retrieves retention policies applicable to a tenant, including global baseline system templates.
    /// </summary>
    /// <param name="tenantId">The unique tenant organization identifier.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>List of applicable retention policies ordered by data category.</returns>
    public async Task<List<RetentionPolicy>> GetByTenantAsync(
        Guid tenantId,
        CancellationToken ct = default
    ) =>
        await AsNoTracking()
            .Where(p => (p.TenantId == null || p.TenantId == tenantId) && !p.IsDeleted)
            .OrderBy(p => p.Category)
            .ToListAsync(ct);

    /// <inheritdoc />
    public async Task<IReadOnlyList<RetentionPolicy>> GetForReportAsync(
        Guid? tenantId,
        int maxRows = 500,
        CancellationToken ct = default
    )
    {
        var boundedTake = Math.Clamp(maxRows, 1, 5_000);
        return await AsNoTracking()
            .Where(p =>
                !p.IsDeleted && (!tenantId.HasValue || p.TenantId == null || p.TenantId == tenantId)
            )
            .OrderBy(p => p.Category)
            .Take(boundedTake)
            .ToListAsync(ct);
    }
}

/// <summary>
/// Repository tracking individual policy execution runs, recording metrics for records processed,
/// anonymized, or purged during automated cleanup cycles.
/// </summary>
/// <param name="context">The compliance module database context.</param>
/// <summary>
/// Represents the RetentionExecutionRepository type.
/// </summary>
public class RetentionExecutionRepository(ComplianceDbContext context)
    : Repository<RetentionExecution, Guid>(context),
        IRetentionExecutionRepository
{
    /// <summary>
    /// Retrieves paginated execution run logs for a specific retention policy.
    /// </summary>
    /// <param name="policyId">The unique retention policy identifier.</param>
    /// <param name="page">Page index (1-based).</param>
    /// <param name="pageSize">Number of records per page.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>List of execution records ordered newest first.</returns>
    public async Task<List<RetentionExecution>> GetByPolicyAsync(
        Guid policyId,
        int page,
        int pageSize,
        CancellationToken ct = default
    ) =>
        await AsNoTracking()
            .Where(e => e.RetentionPolicyId == policyId)
            .OrderByDescending(e => e.StartedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

    /// <inheritdoc />
    public async Task<IReadOnlyList<RetentionExecution>> GetRecentForReportAsync(
        Guid? tenantId,
        DateTime? periodStart,
        DateTime? periodEnd,
        int maxRows = 500,
        CancellationToken ct = default
    )
    {
        var boundedTake = Math.Clamp(maxRows, 1, 5_000);
        var query = AsNoTracking()
            .Where(e =>
                !e.IsDeleted
                && (
                    !tenantId.HasValue
                    || e.RetentionPolicy.TenantId == null
                    || e.RetentionPolicy.TenantId == tenantId
                )
            );

        if (periodStart.HasValue)
            query = query.Where(e => e.StartedAt >= periodStart.Value);

        if (periodEnd.HasValue)
            query = query.Where(e => e.StartedAt <= periodEnd.Value);

        return await query.OrderByDescending(e => e.StartedAt).Take(boundedTake).ToListAsync(ct);
    }
}
