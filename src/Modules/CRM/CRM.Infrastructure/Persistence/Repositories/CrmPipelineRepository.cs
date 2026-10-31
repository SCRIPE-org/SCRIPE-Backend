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

    public CrmPipelineRepository(CRMDbContext context)
        : base(context)
    {
        _context = context;
    }

    public async Task<CrmPipeline?> GetDefaultPipelineAsync(CancellationToken ct = default)
    {
        return await _context.Pipelines
            .Include(p => p.Stages)
            .Where(new NotDeletedSpec<CrmPipeline>())
            .FirstOrDefaultAsync(p => p.Key == "default", ct);
    }

    public async Task<CrmPipeline?> GetByIdWithStagesAsync(Guid id, CancellationToken ct = default)
    {
        return await _context.Pipelines
            .Include(p => p.Stages)
            .Where(new NotDeletedSpec<CrmPipeline>())
            .FirstOrDefaultAsync(p => p.Id == id, ct);
    }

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
            NameEn = "Standard Sales Pipeline",
            NameAr = "مسار المبيعات القياسي"
        };

        var stages = new List<CrmPipelineStage>
        {
            new() { Id = Guid.NewGuid(), PipelineId = pipelineId, StageKey = "default.discovery", SortOrder = 10, LabelEn = "Discovery", LabelAr = "الاستكشاف" },
            new() { Id = Guid.NewGuid(), PipelineId = pipelineId, StageKey = "default.qualification", SortOrder = 20, LabelEn = "Qualification", LabelAr = "التأهيل" },
            new() { Id = Guid.NewGuid(), PipelineId = pipelineId, StageKey = "default.solution_fit", SortOrder = 30, LabelEn = "Solution Fit", LabelAr = "ملاءمة الحل" },
            new() { Id = Guid.NewGuid(), PipelineId = pipelineId, StageKey = "default.proposal", SortOrder = 40, LabelEn = "Proposal", LabelAr = "تقديم العرض" },
            new() { Id = Guid.NewGuid(), PipelineId = pipelineId, StageKey = "default.negotiation", SortOrder = 50, LabelEn = "Negotiation", LabelAr = "التفاوض" }
        };

        pipeline.Stages = stages;
        _context.Pipelines.Add(pipeline);
        await _context.SaveChangesAsync(ct);

        return pipeline;
    }
}
