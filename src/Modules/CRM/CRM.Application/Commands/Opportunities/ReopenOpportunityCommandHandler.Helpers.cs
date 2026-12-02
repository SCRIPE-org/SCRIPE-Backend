using System.Text.Json;
using Core.Application.Common;
using CRM.Application.Authorization;
using CRM.Application.Common;
using CRM.Application.DTOs.Opportunities;
using CRM.Application.Mapping;
using CRM.Domain.Entities;
using CRM.Domain.Enums;

namespace CRM.Application.Commands.Opportunities;

/// <summary>
/// Helper, stage resolution, and replay methods for <see cref="ReopenOpportunityCommandHandler"/>.
/// </summary>
public sealed partial class ReopenOpportunityCommandHandler
{
    private static CrmPipelineStage? ResolveRestoredStage(
        List<CrmPipelineStage> stages,
        CrmOpportunity opportunity
    )
    {
        var proposalStage = stages.FirstOrDefault(s => s.StageKey == "default.proposal");

        CrmPipelineStage? restoredStage = null;
        if (!string.IsNullOrWhiteSpace(opportunity.LastActiveStageKey))
        {
            restoredStage = stages.FirstOrDefault(s =>
                s.StageKey == opportunity.LastActiveStageKey
            );
        }
        restoredStage ??= stages.FirstOrDefault();

        if (restoredStage == null)
        {
            return null;
        }

        // PD-1 Non-Bypassable Party Gate:
        if (
            proposalStage != null
            && restoredStage.SortOrder >= proposalStage.SortOrder
            && !opportunity.PartyId.HasValue
        )
        {
            restoredStage =
                stages
                    .Where(s => s.SortOrder < proposalStage.SortOrder)
                    .OrderByDescending(s => s.SortOrder)
                    .FirstOrDefault()
                ?? stages.First();
        }

        return restoredStage;
    }

    private async Task<Result<CrmOpportunityDto>> ReplayFromReceiptAsync(
        CrmIdempotencyReceipt existingReceipt,
        string payloadHash,
        Guid opportunityId,
        Guid tenantId,
        Guid callerUserId,
        CancellationToken ct
    )
    {
        if (!CrmIdempotencyHelper.HashesMatch(existingReceipt.PayloadHash, payloadHash))
        {
            return CrmIdempotencyHelper.PayloadMismatchError();
        }

        var cached = await _opportunityRepository.GetByIdAsync(opportunityId, ct);
        if (cached == null || cached.IsDeleted || cached.TenantId != tenantId)
        {
            return Error.NotFound("NotFound", "Opportunity was not found.");
        }

        var canViewCached = await _visibilityPolicy.CanViewRecordAsync(
            cached,
            tenantId,
            callerUserId,
            Array.Empty<Guid>(),
            DateTime.UtcNow,
            CrmGrantEntityType.Opportunity,
            ct
        );

        if (!canViewCached)
        {
            return Error.NotFound("NotFound", "Opportunity was not found.");
        }

        await _idempotencyStore.UpdateReplayAsync(existingReceipt.Id, DateTime.UtcNow, ct);
        var replayRestricted = await _restrictedFieldsResolver.GetRestrictedFieldsAsync(
            "crm.opportunities",
            ct
        );
        return CrmOpportunityDtoMapper.MapToDto(
            cached,
            replayRestricted,
            _idEncryption,
            isReplay: true
        );
    }

    private static string ComputePayloadHash(ReopenOpportunityCommand request)
    {
        var canonical = new { request.OpportunityId, Reason = request.Reason.Trim() };
        var json = JsonSerializer.Serialize(canonical);
        return CrmIdempotencyHelper.ComputeSha256(json);
    }
}
