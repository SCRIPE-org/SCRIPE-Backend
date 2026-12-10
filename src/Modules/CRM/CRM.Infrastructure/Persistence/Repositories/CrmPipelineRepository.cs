using Core.Domain.Specifications;
using Core.Infrastructure.Persistence;
using CRM.Domain.Entities;
using CRM.Domain.Interfaces;
using CRM.Infrastructure.Persistence.Seeding;
using Microsoft.EntityFrameworkCore;

namespace CRM.Infrastructure.Persistence.Repositories;

/// <summary>
/// Pure EF Core data-access implementation of <see cref="ICrmPipelineRepository"/>.
/// </summary>
public class CrmPipelineRepository : Repository<CrmPipeline, Guid>, ICrmPipelineRepository
{
    private readonly CRMDbContext _context;

    /// <summary>
    /// Initializes a new instance of the <see cref="CrmPipelineRepository"/> class.
    /// </summary>
    public CrmPipelineRepository(CRMDbContext context)
        : base(context)
    {
        _context = context;
    }

    /// <summary>
    /// Retrieves the tenant's default commercial pipeline with its ordered stages (untracked).
    /// </summary>
    public async Task<CrmPipeline?> GetDefaultPipelineAsync(CancellationToken ct = default)
    {
        var activeDeal = await _context
            .Pipelines.AsNoTracking()
            .Include(p => p.Stages)
            .Include(p => p.Transitions)
                .ThenInclude(t => t.Rules)
            .Where(new NotDeletedSpec<CrmPipeline>())
            .FirstOrDefaultAsync(p => p.EntityType == "deal" && p.IsDefault, ct);

        if (activeDeal != null)
        {
            return activeDeal;
        }

        return await _context
            .Pipelines.AsNoTracking()
            .Include(p => p.Stages)
            .Include(p => p.Transitions)
                .ThenInclude(t => t.Rules)
            .Where(new NotDeletedSpec<CrmPipeline>())
            .FirstOrDefaultAsync(p => p.Key == "default", ct);
    }

    /// <summary>
    /// Retrieves the tracked default commercial pipeline for command mutations.
    /// </summary>
    public async Task<CrmPipeline?> GetDefaultPipelineWithTrackingAsync(
        CancellationToken ct = default
    )
    {
        var activeDeal = await _context
            .Pipelines.Include(p => p.Stages)
            .Include(p => p.Transitions)
                .ThenInclude(t => t.Rules)
            .Where(new NotDeletedSpec<CrmPipeline>())
            .FirstOrDefaultAsync(p => p.EntityType == "deal" && p.IsDefault, ct);

        if (activeDeal != null)
        {
            return activeDeal;
        }

        return await _context
            .Pipelines.Include(p => p.Stages)
            .Include(p => p.Transitions)
                .ThenInclude(t => t.Rules)
            .Where(new NotDeletedSpec<CrmPipeline>())
            .FirstOrDefaultAsync(p => p.Key == "default", ct);
    }

    /// <summary>
    /// Retrieves a commercial pipeline by ID with its stages, transitions, and rules (untracked).
    /// </summary>
    public async Task<CrmPipeline?> GetByIdWithStagesAsync(Guid id, CancellationToken ct = default)
    {
        return await _context
            .Pipelines.AsNoTracking()
            .Include(p => p.Stages)
            .Include(p => p.Transitions)
                .ThenInclude(t => t.Rules)
            .Where(new NotDeletedSpec<CrmPipeline>())
            .FirstOrDefaultAsync(p => p.Id == id, ct);
    }

    /// <summary>
    /// Retrieves a tracked commercial pipeline by ID with its stages, transitions, and rules.
    /// </summary>
    public async Task<CrmPipeline?> GetByIdWithStagesTrackingAsync(
        Guid id,
        CancellationToken ct = default
    )
    {
        return await _context
            .Pipelines.Include(p => p.Stages)
            .Include(p => p.Transitions)
                .ThenInclude(t => t.Rules)
            .Where(new NotDeletedSpec<CrmPipeline>())
            .FirstOrDefaultAsync(p => p.Id == id, ct);
    }

    /// <summary>
    /// Retrieves a commercial pipeline by logical key with its stages, transitions, and rules (untracked).
    /// </summary>
    public async Task<CrmPipeline?> GetByKeyWithStagesAsync(
        string key,
        CancellationToken ct = default
    )
    {
        return await _context
            .Pipelines.AsNoTracking()
            .Include(p => p.Stages)
            .Include(p => p.Transitions)
                .ThenInclude(t => t.Rules)
            .Where(new NotDeletedSpec<CrmPipeline>())
            .FirstOrDefaultAsync(p => p.Key == key, ct);
    }

    /// <summary>
    /// Retrieves a tracked commercial pipeline by logical key with its stages, transitions, and rules.
    /// </summary>
    public async Task<CrmPipeline?> GetByKeyWithStagesTrackingAsync(
        string key,
        CancellationToken ct = default
    )
    {
        return await _context
            .Pipelines.Include(p => p.Stages)
            .Include(p => p.Transitions)
                .ThenInclude(t => t.Rules)
            .Where(new NotDeletedSpec<CrmPipeline>())
            .FirstOrDefaultAsync(p => p.Key == key, ct);
    }

    /// <summary>
    /// Retrieves the active default pipeline for the specified entity type ("deal" or "lead") without mutating database state.
    /// </summary>
    public async Task<CrmPipeline?> GetActivePipelineAsync(
        string entityType,
        CancellationToken ct = default
    )
    {
        var normalizedType = string.Equals(entityType, "lead", StringComparison.OrdinalIgnoreCase)
            ? "lead"
            : "deal";
        var active = await _context
            .Pipelines.AsNoTracking()
            .Include(p => p.Stages)
            .Include(p => p.Transitions)
                .ThenInclude(t => t.Rules)
            .Where(new NotDeletedSpec<CrmPipeline>())
            .FirstOrDefaultAsync(p => p.EntityType == normalizedType && p.IsDefault, ct);

        if (active != null)
        {
            return active;
        }

        var ambientTenantId = _context.AmbientTenantId ?? Guid.Empty;
        if (normalizedType == "deal")
        {
            return await GetDefaultPipelineAsync(ct)
                ?? CrmPipelineSeedCatalog.CreateDefaultDealPipeline(ambientTenantId);
        }

        var all = await GetAllPipelinesAsync(ct);
        return all.FirstOrDefault(p => p.EntityType == "lead" && p.IsDefault)
            ?? all.FirstOrDefault(p => p.EntityType == "lead")
            ?? CrmPipelineSeedCatalog.BuildLeadWorkflowCatalog(ambientTenantId).FirstOrDefault();
    }

    /// <summary>
    /// Retrieves all Deal and Lead pipelines for the ambient tenant.
    /// </summary>
    public async Task<IReadOnlyList<CrmPipeline>> GetAllPipelinesAsync(
        CancellationToken ct = default
    )
    {
        return await _context
            .Pipelines.AsNoTracking()
            .Include(p => p.Stages)
            .Include(p => p.Transitions)
                .ThenInclude(t => t.Rules)
            .Where(new NotDeletedSpec<CrmPipeline>())
            .OrderBy(p => p.EntityType)
            .ThenByDescending(p => p.IsDefault)
            .ThenBy(p => p.Key)
            .ToListAsync(ct);
    }

    /// <summary>
    /// Atomically migrates all Deal or Lead records currently in oldStageKey to replacementStage.
    /// </summary>
    public async Task<int> ReplaceStageInRecordsAsync(
        string entityType,
        string oldStageKey,
        CrmPipelineStage replacementStage,
        CancellationToken ct = default
    )
    {
        var normalizedType = string.Equals(entityType, "lead", StringComparison.OrdinalIgnoreCase)
            ? "lead"
            : "deal";
        var trimmedOld = oldStageKey.Trim();

        if (normalizedType == "lead")
        {
            var leads = await _context
                .Leads.Where(new NotDeletedSpec<CrmLead>())
                .Where(l =>
                    l.StageKey == trimmedOld
                    && (l.PipelineId == replacementStage.PipelineId || !l.PipelineId.HasValue)
                )
                .ToListAsync(ct);

            foreach (var lead in leads)
            {
                lead.MoveWorkflowStage(
                    replacementStage.StageKey,
                    replacementStage.StatusCategory ?? "in_progress",
                    replacementStage.LabelEn,
                    replacementStage.LabelAr ?? replacementStage.LabelEn,
                    replacementStage.PipelineId,
                    replacementStage.Id
                );
            }

            return leads.Count;
        }

        var deals = await _context
            .Opportunities.Where(new NotDeletedSpec<CrmOpportunity>())
            .Where(o =>
                o.PipelineId == replacementStage.PipelineId
                && o.StageKey == trimmedOld
                && o.Status == Domain.Enums.OpportunityStatus.Open
            )
            .ToListAsync(ct);

        var parentVersion = await _context
            .Pipelines.AsNoTracking()
            .Where(p => p.Id == replacementStage.PipelineId)
            .Select(p => p.Version)
            .FirstOrDefaultAsync(ct);
        var effectiveVersion = parentVersion > 0 ? parentVersion : 1;
        var utcNow = DateTime.UtcNow;

        foreach (var deal in deals)
        {
            var fromKey = deal.StageKey;
            var fromLabelEn = deal.StageLabelEnSnapshot;
            var fromLabelAr = deal.StageLabelArSnapshot;

            deal.MoveStage(
                replacementStage.Id,
                replacementStage.StageKey,
                replacementStage.LabelEn,
                replacementStage.LabelAr,
                effectiveVersion
            );

            _context.OpportunityStageHistory.Add(
                new CrmOpportunityStageHistory
                {
                    Id = Guid.NewGuid(),
                    TenantId = deal.TenantId,
                    OpportunityId = deal.Id,
                    PipelineId = deal.PipelineId,
                    PipelineVersion = effectiveVersion,
                    FromStageKey = fromKey,
                    ToStageKey = replacementStage.StageKey,
                    FromStageLabelEnSnapshot = fromLabelEn,
                    FromStageLabelArSnapshot = fromLabelAr,
                    ToStageLabelEnSnapshot = replacementStage.LabelEn,
                    ToStageLabelArSnapshot = replacementStage.LabelAr,
                    FromStatus = deal.Status,
                    ToStatus = deal.Status,
                    TransitionKind = Domain
                        .Enums
                        .OpportunityStageTransitionKind
                        .OverrideSkipForward,
                    UsedStageOverride = true,
                    Reason =
                        $"Stage '{fromKey}' removed and replaced with '{replacementStage.StageKey}'",
                    ActorUserId = deal.OwnerUserId ?? deal.CreatedBy ?? Guid.Empty,
                    OccurredAtUtc = utcNow,
                }
            );
        }

        return deals.Count;
    }

    /// <summary>
    /// Ensures the tenant's default commercial pipeline exists for command mutations, creating and persisting a 5-stage default if absent.
    /// </summary>
    public async Task<CrmPipeline> EnsureDefaultPipelineAsync(CancellationToken ct = default)
    {
        var existing = await GetDefaultPipelineWithTrackingAsync(ct);
        if (existing != null)
        {
            return existing;
        }

        var resolvedTenantId = _context.AmbientTenantId ?? Guid.Empty;
        var pipeline = CrmPipelineSeedCatalog.CreateDefaultDealPipeline(resolvedTenantId);

        _context.Pipelines.Add(pipeline);
        try
        {
            await _context.SaveChangesAsync(ct);
            return pipeline;
        }
        catch (DbUpdateException)
        {
            _context.Entry(pipeline).State = EntityState.Detached;
            foreach (var stage in pipeline.Stages)
            {
                _context.Entry(stage).State = EntityState.Detached;
            }

            var concurrentWinner = await GetDefaultPipelineWithTrackingAsync(ct);
            if (concurrentWinner != null)
            {
                return concurrentWinner;
            }

            throw;
        }
    }

    /// <inheritdoc />
    public Task EnsureSeedCatalogAsync(Guid tenantId, CancellationToken ct = default) =>
        tenantId == Guid.Empty
            ? Task.CompletedTask
            : CrmPipelineSeeder.SeedDefaultPipelinesAsync(_context, null, tenantId, ct);
}
