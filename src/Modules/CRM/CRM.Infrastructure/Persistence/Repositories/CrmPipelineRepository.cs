using Core.Domain.Specifications;
using Core.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using CRM.Domain.Entities;
using CRM.Domain.Interfaces;

namespace CRM.Infrastructure.Persistence.Repositories;

/// <summary>
/// EF Core implementation of ICrmPipelineRepository.
/// </summary>
public class CrmPipelineRepository : Repository<CrmPipeline, Guid>, ICrmPipelineRepository
{
    private readonly CRMDbContext _context;
    private bool _schemaEnsured;

    /// <summary>
    /// Initializes a new instance of the <see cref="CrmPipelineRepository"/> class.
    /// </summary>
    public CrmPipelineRepository(CRMDbContext context)
        : base(context)
    {
        _context = context;
    }

    /// <summary>
    /// Retrieves the tenant's default commercial pipeline with its ordered stages.
    /// </summary>
    public async Task<CrmPipeline?> GetDefaultPipelineAsync(CancellationToken ct = default)
    {
        await EnsurePipelineColumnsIfNeededAsync(ct);
        return await _context.Pipelines
            .Include(p => p.Stages)
            .Include(p => p.Transitions)
                .ThenInclude(t => t.Rules)
            .Where(new NotDeletedSpec<CrmPipeline>())
            .FirstOrDefaultAsync(p => p.Key == "default", ct);
    }

    /// <summary>
    /// Retrieves a commercial pipeline by ID with its stages.
    /// </summary>
    public async Task<CrmPipeline?> GetByIdWithStagesAsync(Guid id, CancellationToken ct = default)
    {
        await EnsurePipelineColumnsIfNeededAsync(ct);
        return await _context.Pipelines
            .Include(p => p.Stages)
            .Include(p => p.Transitions)
                .ThenInclude(t => t.Rules)
            .Where(new NotDeletedSpec<CrmPipeline>())
            .FirstOrDefaultAsync(p => p.Id == id, ct);
    }

    /// <summary>
    /// Ensures the tenant's default commercial pipeline exists, creating and persisting it if absent.
    /// </summary>
    public async Task<CrmPipeline> EnsureDefaultPipelineAsync(CancellationToken ct = default)
    {
        var existing = await GetDefaultPipelineAsync(ct);
        if (existing != null)
        {
            return existing;
        }

        var pipelineId = Guid.NewGuid();
        var pipeline = new CrmPipeline
        {
            Id = pipelineId,
            Key = "default",
            NameEn = "Standard Commercial Pipeline",
            NameAr = "مسار الصفقات القياسي"
        };

        var stages = new List<CrmPipelineStage>
        {
            new() { Id = Guid.NewGuid(), PipelineId = pipelineId, StageKey = "default.discovery", SortOrder = 1, LabelEn = "Discovery", LabelAr = "الاستكشاف", ProbabilityPercent = null },
            new() { Id = Guid.NewGuid(), PipelineId = pipelineId, StageKey = "default.qualification", SortOrder = 2, LabelEn = "Qualification", LabelAr = "التأهيل", ProbabilityPercent = null },
            new() { Id = Guid.NewGuid(), PipelineId = pipelineId, StageKey = "default.solution_fit", SortOrder = 3, LabelEn = "Solution Fit", LabelAr = "ملاءمة الحل", ProbabilityPercent = null },
            new() { Id = Guid.NewGuid(), PipelineId = pipelineId, StageKey = "default.proposal", SortOrder = 4, LabelEn = "Proposal", LabelAr = "تقديم العرض", ProbabilityPercent = null },
            new() { Id = Guid.NewGuid(), PipelineId = pipelineId, StageKey = "default.negotiation", SortOrder = 5, LabelEn = "Negotiation", LabelAr = "التفاوض", ProbabilityPercent = null }
        };

        pipeline.Stages = stages;
        _context.Pipelines.Add(pipeline);
        await _context.SaveChangesAsync(ct);

        return pipeline;
    }

    private async Task EnsurePipelineColumnsIfNeededAsync(CancellationToken ct)
    {
        if (_schemaEnsured)
        {
            return;
        }

        await CRMModuleSeeder.EnsureSettingsTablesAsync(_context, null, ct);
        _schemaEnsured = true;
    }
}
