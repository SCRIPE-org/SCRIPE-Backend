using System.Text.Json;
using Core.Application.Common;
using CRM.Application.Common;
using CRM.Application.DTOs.Opportunities;
using CRM.Application.Mapping;
using CRM.Domain.Entities;
using CRM.Domain.Enums;

namespace CRM.Application.Commands.Opportunities;

/// <summary>
/// Exit-field collection and idempotency replay helpers for <see cref="UpdateOpportunityCommandHandler"/>.
/// </summary>
public sealed partial class UpdateOpportunityCommandHandler
{
    private static HashSet<string> CollectTraversedExitFields(
        CrmPipeline pipeline,
        CrmPipelineStage? currentStage
    )
    {
        var traversedExitFields = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (currentStage == null)
        {
            return traversedExitFields;
        }

        var priorStages = pipeline.Stages.Where(s =>
            s.SortOrder < currentStage.SortOrder
            && !string.IsNullOrWhiteSpace(s.RequiredExitFieldsJson)
        );
        foreach (var priorStage in priorStages)
        {
            try
            {
                var fields = JsonSerializer.Deserialize<List<string>>(
                    priorStage.RequiredExitFieldsJson!
                );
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

    private Error? ValidateStageLockedFields(
        CrmOpportunity opportunity,
        CrmPipeline pipeline,
        CrmPipelineStage? currentStage,
        UpdateOpportunityCommand request,
        Guid? newAccountId,
        Guid? newContactId,
        bool isTargetCloseDateRestricted = false
    )
    {
        if (currentStage is null)
        {
            return null;
        }

        var spec = CRM.Application.Mapping.WorkflowPipelineMapper.BuildSpec(
            pipeline,
            pipeline.Stages.OrderBy(s => s.SortOrder).ToList(),
            out _
        );

        var stageSpec = spec.Stages.FirstOrDefault(s =>
            string.Equals(s.StageKey, currentStage.StageKey, StringComparison.OrdinalIgnoreCase)
        );

        string? lockedFieldsRaw = null;
        stageSpec?.Properties?.TryGetValue("lockedFields", out lockedFieldsRaw);

        if (string.IsNullOrWhiteSpace(lockedFieldsRaw))
        {
            return null;
        }

        var lockedSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (lockedFieldsRaw.TrimStart().StartsWith('['))
        {
            try
            {
                var arr = JsonSerializer.Deserialize<List<string>>(lockedFieldsRaw);
                if (arr != null)
                {
                    foreach (var item in arr)
                    {
                        if (!string.IsNullOrWhiteSpace(item))
                            lockedSet.Add(item.Trim());
                    }
                }
            }
            catch (JsonException)
            {
                // Fallback to CSV below
            }
        }

        if (lockedSet.Count == 0)
        {
            foreach (
                var item in lockedFieldsRaw.Split(
                    ',',
                    StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries
                )
            )
            {
                lockedSet.Add(item.Trim('[', ']', '"', ' '));
            }
        }

        if (lockedSet.Count == 0)
        {
            return null;
        }

        var canBypassLock =
            _currentUser.IsSystemProtectedUser
            || _currentUser.HasPermission("crm.opportunities.stage.override")
            || _currentUser.HasRole("pipe_role:finance_gatekeeper")
            || _currentUser.HasRole("finance_gatekeeper")
            || (
                _currentUser.Roles?.Any(r =>
                    string.Equals(
                        r,
                        "pipe_role:finance_gatekeeper",
                        StringComparison.OrdinalIgnoreCase
                    ) || string.Equals(r, "finance_gatekeeper", StringComparison.OrdinalIgnoreCase)
                )
                ?? false
            );

        if (canBypassLock)
        {
            return null;
        }

        if (
            lockedSet.Contains("title")
            && request.Title is not null
            && !string.Equals(request.Title.Trim(), opportunity.Title, StringComparison.Ordinal)
        )
        {
            return Error.Forbidden(
                "CRM_STAGE_FIELD_LOCKED",
                $"Field 'title' is locked in stage '{currentStage.LabelEn}' unless authorized by Finance Gatekeeper or Stage Override."
            );
        }

        if (
            lockedSet.Contains("estimatedAmount")
            && request.EstimatedAmount.HasValue
            && request.EstimatedAmount.Value != opportunity.EstimatedAmount
        )
        {
            return Error.Forbidden(
                "CRM_STAGE_FIELD_LOCKED",
                $"Field 'estimatedAmount' is locked in stage '{currentStage.LabelEn}' unless authorized by Finance Gatekeeper or Stage Override."
            );
        }

        if (
            lockedSet.Contains("currencyCode")
            && request.CurrencyCode is not null
            && !string.Equals(
                request.CurrencyCode.Trim(),
                opportunity.CurrencyCode,
                StringComparison.OrdinalIgnoreCase
            )
        )
        {
            return Error.Forbidden(
                "CRM_STAGE_FIELD_LOCKED",
                $"Field 'currencyCode' is locked in stage '{currentStage.LabelEn}' unless authorized by Finance Gatekeeper or Stage Override."
            );
        }

        if (
            lockedSet.Contains("targetCloseDate")
            && !isTargetCloseDateRestricted
            && request.TargetCloseDate != opportunity.TargetCloseDate
        )
        {
            return Error.Forbidden(
                "CRM_STAGE_FIELD_LOCKED",
                $"Field 'targetCloseDate' is locked in stage '{currentStage.LabelEn}' unless authorized by Finance Gatekeeper or Stage Override."
            );
        }

        if (
            lockedSet.Contains("dealKind")
            && request.DealKind.HasValue
            && request.DealKind.Value != opportunity.DealKind
        )
        {
            return Error.Forbidden(
                "CRM_STAGE_FIELD_LOCKED",
                $"Field 'dealKind' is locked in stage '{currentStage.LabelEn}' unless authorized by Finance Gatekeeper or Stage Override."
            );
        }

        if (lockedSet.Contains("accountId") && newAccountId != opportunity.AccountId)
        {
            return Error.Forbidden(
                "CRM_STAGE_FIELD_LOCKED",
                $"Field 'accountId' is locked in stage '{currentStage.LabelEn}' unless authorized by Finance Gatekeeper or Stage Override."
            );
        }

        if (lockedSet.Contains("canonicalContactId") && newContactId != opportunity.CanonicalContactId)
        {
            return Error.Forbidden(
                "CRM_STAGE_FIELD_LOCKED",
                $"Field 'canonicalContactId' is locked in stage '{currentStage.LabelEn}' unless authorized by Finance Gatekeeper or Stage Override."
            );
        }

        return null;
    }

    private static string ComputePayloadHash(UpdateOpportunityCommand request)
    {
        var canonical = new
        {
            request.OpportunityId,
            Title = request.Title?.Trim(),
            request.EstimatedAmount,
            CurrencyCode = request.CurrencyCode?.Trim().ToUpperInvariant(),
            request.TargetCloseDate,
            DealKind = request.DealKind?.ToString(),
            request.AccountId,
            request.CanonicalContactId,
        };
        var json = JsonSerializer.Serialize(canonical);
        return CrmIdempotencyHelper.ComputeSha256(json);
    }
}
