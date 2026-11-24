using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Core.Application.Common;
using CRM.Application.DTOs.Leads;
using CRM.Application.DTOs.Opportunities;
using CRM.Application.Mapping;
using CRM.Domain.Entities;
using CRM.Domain.Enums;

namespace CRM.Application.Commands.Leads;

/// <summary>
/// Idempotent replay and payload hashing helpers for <see cref="ConvertLeadToOpportunityCommandHandler"/>.
/// </summary>
public sealed partial class ConvertLeadToOpportunityCommandHandler
{
    private async Task<Result<ConvertLeadResultDto>> BuildReplayResponseAsync(
        CrmIdempotencyReceipt existingReceipt,
        Guid leadId,
        Guid tenantId,
        Guid callerUserId,
        CancellationToken ct
    )
    {
        var cachedLead = await _leadRepository.GetByIdAsync(leadId, ct);
        if (
            cachedLead == null
            || cachedLead.IsDeleted
            || cachedLead.TenantId != tenantId
            || !cachedLead.ConvertedOpportunityId.HasValue
        )
        {
            return Error.NotFound("NotFound", "Lead was not found.");
        }

        var cachedOpportunity = await _opportunityRepository.GetByIdAsync(
            cachedLead.ConvertedOpportunityId.Value,
            ct
        );
        if (
            cachedOpportunity == null
            || cachedOpportunity.IsDeleted
            || cachedOpportunity.TenantId != tenantId
        )
        {
            return Error.NotFound("NotFound", "Opportunity was not found.");
        }

        var canViewCached = await _visibilityPolicy.CanViewRecordAsync(
            cachedLead,
            tenantId,
            callerUserId,
            Array.Empty<Guid>(),
            DateTime.UtcNow,
            CrmGrantEntityType.Lead,
            ct
        );

        if (!canViewCached)
        {
            return Error.NotFound("NotFound", "Lead was not found.");
        }

        await _idempotencyStore.UpdateReplayAsync(existingReceipt.Id, DateTime.UtcNow, ct);
        var leadRestricted = await _restrictedFieldsResolver.GetRestrictedFieldsAsync(
            "crm.leads",
            ct
        );
        var oppRestricted = await _restrictedFieldsResolver.GetRestrictedFieldsAsync(
            "crm.opportunities",
            ct
        );
        var leadDto = CrmLeadDtoMapper.MapToDto(
            cachedLead,
            leadRestricted,
            _idEncryption,
            isReplay: true
        );
        var oppDto = CrmOpportunityDtoMapper.MapToDto(
            cachedOpportunity,
            oppRestricted,
            _idEncryption,
            isReplay: true
        );
        return new ConvertLeadResultDto(leadDto, oppDto);
    }

    private static string ComputePayloadHash(ConvertLeadToOpportunityCommand request)
    {
        var canonical = new
        {
            request.LeadId,
            OpportunityTitle = request.OpportunityTitle.Trim(),
            request.EstimatedAmount,
            CurrencyCode = string.IsNullOrWhiteSpace(request.CurrencyCode)
                ? "SAR"
                : request.CurrencyCode.Trim().ToUpperInvariant(),
            TargetStageKey = request.TargetStageKey?.Trim(),
            request.TargetCloseDate,
            DealKind = request.DealKind.ToString(),
            DirectCreateRationale = request.DirectCreateRationale?.Trim(),
        };
        var json = JsonSerializer.Serialize(canonical);
        return ComputeSha256(json);
    }

    private static string ComputeSha256(string input)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(input));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }
}
