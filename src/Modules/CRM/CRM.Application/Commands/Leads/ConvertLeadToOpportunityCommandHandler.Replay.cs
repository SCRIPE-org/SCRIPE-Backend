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
    private Result<(Guid TenantId, Guid CallerUserId)> ValidateCallerContext()
    {
        var tenantId = _currentUser.EffectiveTenantId;
        if (!tenantId.HasValue || tenantId.Value == Guid.Empty)
        {
            return Error.Forbidden(
                "CRM_TENANT_CONTEXT_REQUIRED",
                "A valid tenant context is required."
            );
        }

        var callerUserId = _currentUser.Id;
        if (!callerUserId.HasValue || callerUserId.Value == Guid.Empty)
        {
            return Error.Unauthorized(
                "NotAuthenticated",
                "An authenticated user context is required."
            );
        }

        if (
            !_currentUser.IsSystemProtectedAdmin
            && !_currentUser.HasPermission("crm.opportunities.create")
        )
        {
            return Error.Forbidden(
                "CRM_FORBIDDEN",
                "Missing required permission: crm.opportunities.create."
            );
        }

        return (tenantId.Value, callerUserId.Value);
    }

    private async Task<
        Result<(
            Guid LeadId,
            string IdempotencyKeyHash,
            string PayloadHash,
            Result<ConvertLeadResultDto>? ReplayResult
        )>
    > ValidateAndCheckReplayAsync(
        ConvertLeadToOpportunityCommand request,
        Guid tenantId,
        Guid callerUserId,
        CancellationToken ct
    )
    {
        var decryptedLeadId = _idEncryption.TryDecrypt(request.LeadId);
        if (!decryptedLeadId.HasValue || decryptedLeadId.Value == Guid.Empty)
            return Error.NotFound("NotFound", "Lead was not found.");

        var leadId = decryptedLeadId.Value;
        if (string.IsNullOrWhiteSpace(request.IdempotencyKey))
            return Error.Validation("CRM_IDEMPOTENCY_KEY_REQUIRED", "Idempotency key is required.");

        var idempotencyKey = request.IdempotencyKey.Trim();
        if (idempotencyKey.Length is < 8 or > 128)
            return Error.Validation(
                "CRM_IDEMPOTENCY_KEY_INVALID",
                "Idempotency key must be between 8 and 128 characters."
            );

        var idempotencyKeyHash = ComputeSha256(idempotencyKey);
        var payloadHash = ComputePayloadHash(request);

        var existingReceipt = await _idempotencyStore.GetReceiptAsync(
            tenantId,
            "crm.leads.convert",
            idempotencyKeyHash,
            ct
        );
        if (existingReceipt is null)
            return (leadId, idempotencyKeyHash, payloadHash, null);

        if (
            !CRM.Application.Common.CrmIdempotencyHelper.HashesMatch(
                existingReceipt.PayloadHash,
                payloadHash
            )
        )
        {
            return Error.Conflict(
                "CRM_IDEMPOTENCY_KEY_PAYLOAD_MISMATCH",
                "An idempotency key collision with mismatched payload was detected."
            );
        }

        var replay = await BuildReplayResponseAsync(
            existingReceipt,
            leadId,
            tenantId,
            callerUserId,
            ct
        );
        return (leadId, idempotencyKeyHash, payloadHash, replay);
    }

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
