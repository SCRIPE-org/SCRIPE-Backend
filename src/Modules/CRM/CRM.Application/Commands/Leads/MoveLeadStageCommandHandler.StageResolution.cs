using CRM.Application.DTOs.Leads;
using CRM.Application.Mapping;
using CRM.Domain.Entities;

namespace CRM.Application.Commands.Leads;

/// <summary>
/// Stage lookup and response DTO projection helpers for <see cref="MoveLeadStageCommandHandler"/>.
/// </summary>
public sealed partial class MoveLeadStageCommandHandler
{
    private async Task<(
        CrmPipeline? Pipeline,
        List<CrmPipelineStage> Stages,
        string CurrentStageKey,
        CrmPipelineStage? CurrentStage,
        CrmPipelineStage? TargetStage
    )> ResolveLeadPipelineStagesAsync(CrmLead lead, string rawTargetStageKey, CancellationToken ct)
    {
        var pipeline = lead.PipelineId.HasValue
            ? await _pipelineRepository.GetByIdWithStagesAsync(lead.PipelineId.Value, ct)
            : null;
        pipeline ??= await _pipelineRepository.GetActivePipelineAsync("lead", ct);
        var stages = pipeline?.Stages.OrderBy(s => s.SortOrder).ToList()
            ?? new List<CrmPipelineStage>();

        var currentStageKey = !string.IsNullOrWhiteSpace(lead.StageKey)
            ? lead.StageKey
            : MapStatusToStageKey(lead.Status);

        var currentStage = stages.FirstOrDefault(s =>
            string.Equals(s.StageKey, currentStageKey, StringComparison.OrdinalIgnoreCase)
        );

        var targetStageKey = rawTargetStageKey.Trim();
        var targetStage = stages.FirstOrDefault(s =>
            string.Equals(s.StageKey, targetStageKey, StringComparison.OrdinalIgnoreCase)
        );

        if (targetStage is null && stages.Count > 0)
        {
            if (
                string.Equals(
                    targetStageKey,
                    "lead.disqualified",
                    StringComparison.OrdinalIgnoreCase
                )
                || string.Equals(targetStageKey, "disqualified", StringComparison.OrdinalIgnoreCase)
            )
            {
                targetStage = stages.FirstOrDefault(s =>
                    string.Equals(s.StatusCategory, "lost", StringComparison.OrdinalIgnoreCase)
                    || s.StageKey.EndsWith(".disqualified", StringComparison.OrdinalIgnoreCase)
                );
            }
            else if (
                string.Equals(targetStageKey, "lead.converted", StringComparison.OrdinalIgnoreCase)
                || string.Equals(targetStageKey, "converted", StringComparison.OrdinalIgnoreCase)
            )
            {
                targetStage = stages.FirstOrDefault(s =>
                    string.Equals(s.StatusCategory, "done", StringComparison.OrdinalIgnoreCase)
                    || s.StageKey.EndsWith(".converted", StringComparison.OrdinalIgnoreCase)
                );
            }
        }

        return (pipeline, stages, currentStageKey, currentStage, targetStage);
    }

    private async Task<CrmLeadDto> MapUpdatedLeadDtoAsync(
        CrmLead lead,
        Guid tenantId,
        bool triggersDealConversion,
        CancellationToken ct
    )
    {
        var restrictedFields = await _restrictedFieldsResolver.GetRestrictedFieldsAsync(
            "crm.leads",
            ct
        );
        var displayNames =
            await CRM.Application.Common.CrmDisplayNameResolutionHelper.ResolveForLeadsAsync(
                tenantId,
                [lead],
                _contactReadService,
                _accountContactRefRepository,
                _tenantUserLookupReader,
                null,
                ct
            );
        var dto = CrmLeadDtoMapper.MapToDto(
            lead,
            restrictedFields,
            _idEncryption,
            isReplay: false,
            displayNames.GetValueOrDefault(lead.Id)
        );
        return dto with
        {
            TriggerDealConversion = triggersDealConversion,
            ConvertedOpportunityId = lead.ConvertedOpportunityId.HasValue
                ? _idEncryption.Encrypt(lead.ConvertedOpportunityId.Value)
                : null,
        };
    }
}
