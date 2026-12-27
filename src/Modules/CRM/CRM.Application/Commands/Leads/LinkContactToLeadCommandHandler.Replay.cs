using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Core.Application.Common;
using CRM.Application.DTOs.Leads;
using CRM.Application.Mapping;
using CRM.Domain.Entities;
using CRM.Domain.Enums;

namespace CRM.Application.Commands.Leads;

/// <summary>
/// Replay and payload hashing helpers for <see cref="LinkContactToLeadCommandHandler"/>.
/// </summary>
public sealed partial class LinkContactToLeadCommandHandler
{
    private async Task<Result<CrmLeadDto>> BuildReplayResponseAsync(
        CrmIdempotencyReceipt existingReceipt,
        Guid leadId,
        Guid tenantId,
        Guid callerUserId,
        CancellationToken ct
    )
    {
        var cachedLead = await _leadRepository.GetByIdAsync(leadId, ct);
        if (cachedLead == null || cachedLead.IsDeleted || cachedLead.TenantId != tenantId)
        {
            return Error.NotFound("NotFound", "Lead was not found.");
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
        var replayRestricted = await _restrictedFieldsResolver.GetRestrictedFieldsAsync(
            "crm.leads",
            ct
        );
        return CrmLeadDtoMapper.MapToDto(
            cachedLead,
            replayRestricted,
            _idEncryption,
            isReplay: true
        );
    }

    private static string ComputePayloadHash(LinkContactToLeadCommand request)
    {
        var canonical = new
        {
            request.LeadId,
            request.OrganizationContactId,
            request.PersonContactId,
            request.AccountId,
            request.CreateMissingContacts,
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
