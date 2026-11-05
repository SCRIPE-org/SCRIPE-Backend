using System.Text.Json;
using Core.Application.Common;
using CRM.Application.Common;
using CRM.Application.Opportunities.DTOs;
using CRM.Domain.Entities;
using CRM.Domain.Enums;

namespace CRM.Application.Opportunities.Commands;

/// <summary>
/// Exit-field collection and idempotency replay helpers for <see cref="UpdateOpportunityCommandHandler"/>.
/// </summary>
public sealed partial class UpdateOpportunityCommandHandler
{
    private static HashSet<string> CollectTraversedExitFields(CrmPipeline pipeline, CrmPipelineStage? currentStage)
    {
        var traversedExitFields = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (currentStage == null)
        {
            return traversedExitFields;
        }

        var priorStages = pipeline.Stages
            .Where(s => s.SortOrder < currentStage.SortOrder && !string.IsNullOrWhiteSpace(s.RequiredExitFieldsJson));
        foreach (var priorStage in priorStages)
        {
            try
            {
                var fields = JsonSerializer.Deserialize<List<string>>(priorStage.RequiredExitFieldsJson!);
                if (fields != null)
                {
                    foreach (var f in fields)
                    {
                        if (!string.IsNullOrWhiteSpace(f))
                        {
                            traversedExitFields.Add(f.Trim());
                        }
                    }
                }
            }
            catch (JsonException)
            {
                // Ignore malformed legacy JSON
            }
        }

        return traversedExitFields;
    }

    private async Task<Result<CrmOpportunityDto>> ReplayFromReceiptAsync(
        CrmIdempotencyReceipt existingReceipt,
        string payloadHash,
        Guid opportunityId,
        Guid tenantId,
        Guid callerUserId,
        CancellationToken ct)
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
            ct);

        if (!canViewCached)
        {
            return Error.NotFound("NotFound", "Opportunity was not found.");
        }

        await _idempotencyStore.UpdateReplayAsync(existingReceipt.Id, DateTime.UtcNow, ct);
        var replayRestricted = await _restrictedFieldsResolver.GetRestrictedFieldsAsync("crm.opportunities", ct);
        return CrmOpportunityDtoMapper.MapToDto(cached, replayRestricted, _idEncryption, isReplay: true);
    }

    private static string ComputePayloadHash(UpdateOpportunityCommand request)
    {
        var canonical = new
        {
            request.OpportunityId,
            Title = request.Title.Trim(),
            request.EstimatedAmount,
            CurrencyCode = request.CurrencyCode.Trim().ToUpperInvariant(),
            request.TargetCloseDate,
            DealKind = request.DealKind.ToString(),
            request.AccountId,
            request.PartyId
        };
        var json = JsonSerializer.Serialize(canonical);
        return CrmIdempotencyHelper.ComputeSha256(json);
    }
}
