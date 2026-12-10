using Core.Application.Abstractions;
using CRM.Application.Abstractions;
using CRM.Application.DTOs.Pipelines;
using CRM.Application.Queries.Pipelines;
using CRM.Domain.Entities;
using CRM.Infrastructure.Persistence.Seeding;

namespace CRM.Infrastructure.Services;

/// <summary>
/// Exposes the canonical CRM Deal and Lead pipeline catalog as read-only bilingual DTO templates.
/// </summary>
public sealed class CrmPipelineTemplateProvider : ICrmPipelineTemplateProvider
{
    private readonly IIdEncryptionService _idEncryption;

    public CrmPipelineTemplateProvider(IIdEncryptionService idEncryption)
    {
        _idEncryption = idEncryption;
    }

    public IReadOnlyList<PipelineDefinitionDto> GetTemplates()
    {
        var templates = new List<CrmPipeline>
        {
            CrmPipelineSeedCatalog.CreateDefaultDealPipeline(Guid.Empty),
        };
        templates.AddRange(CrmPipelineSeedCatalog.BuildSeedWorkflowCatalog(null));

        return templates
            .Select(p => GetAllPipelinesQueryHandler.MapPipeline(p, _idEncryption))
            .ToList();
    }
}
