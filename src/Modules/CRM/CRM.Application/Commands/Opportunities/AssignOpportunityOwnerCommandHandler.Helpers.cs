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
/// Helper and replay methods for <see cref="AssignOpportunityOwnerCommandHandler"/>.
/// </summary>
public sealed partial class AssignOpportunityOwnerCommandHandler
{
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

    private static string ComputePayloadHash(AssignOpportunityOwnerCommand request)
    {
        var canonical = new
        {
            request.OpportunityId,
            request.OwnerUserId,
            request.OwnerTeamId,
            AssignmentReason = request.AssignmentReason?.Trim(),
        };
        var json = JsonSerializer.Serialize(canonical);
        return CrmIdempotencyHelper.ComputeSha256(json);
    }
}
