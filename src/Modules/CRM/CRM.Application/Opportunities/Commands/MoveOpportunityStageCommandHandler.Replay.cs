using System.Text.Json;
using Core.Application.Common;
using CRM.Application.Common;
using CRM.Application.Opportunities.DTOs;
using CRM.Domain.Entities;
using CRM.Domain.Enums;

namespace CRM.Application.Opportunities.Commands;

/// <summary>
/// Activity timeline logging, idempotent replay, and payload hashing helpers for <see cref="MoveOpportunityStageCommandHandler"/>.
/// </summary>
public sealed partial class MoveOpportunityStageCommandHandler
{
    private async Task AppendStageMovedActivityIfEnabledAsync(
        CrmOpportunity opportunity,
        CrmPipelineStage targetStage,
        string fromStageKey,
        string fromStageLabelEn,
        OpportunityStageTransitionKind transitionKind,
        bool usedOverride,
        string? effectiveReason,
        MoveOpportunityStageCommand request,
        Guid tenantId,
        Guid callerUserId,
        DateTime utcNow,
        CancellationToken ct)
    {
        if (_activityRepository == null)
        {
            return;
        }

        var summary = $"Stage transitioned: {fromStageLabelEn} → {targetStage.LabelEn}";
        var bodyParts = new List<string>();
        if (!string.IsNullOrWhiteSpace(effectiveReason))
        {
            bodyParts.Add(effectiveReason);
        }
        if (!string.IsNullOrWhiteSpace(request.PrimaryContactRole))
        {
            bodyParts.Add($"Primary Contact Role: {request.PrimaryContactRole.Trim()}");
        }
        if (request.SolutionFitConfirmed == true)
        {
            bodyParts.Add("Solution Fit Confirmed: Yes");
        }

        var stageActivity = new CrmSalesActivity
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            OpportunityId = opportunity.Id,
            AccountId = opportunity.AccountId,
            LeadId = opportunity.LeadId,
            PartyId = opportunity.PartyId,
            ActivityKind = SalesActivityKind.StageMoved,
            Summary = summary,
            BodyText = bodyParts.Count > 0 ? string.Join(" | ", bodyParts) : null,
            MetadataJson = JsonSerializer.Serialize(new
            {
                fromStageKey,
                toStageKey = targetStage.StageKey,
                transitionKind = transitionKind.ToString(),
                usedStageOverride = usedOverride,
                primaryContactRole = opportunity.PrimaryContactRole,
                solutionFitConfirmed = opportunity.SolutionFitConfirmed
            }),
            ContainsPii = false,
            ActorUserId = callerUserId,
            ActorDisplaySnapshot = _currentUser.Username ?? "CRM User",
            OccurredAtUtc = utcNow,
            IsActive = true
        };

        await _activityRepository.AddAsync(stageActivity, ct);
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

    private static string ComputePayloadHash(MoveOpportunityStageCommand request)
    {
        var canonical = new
        {
            request.OpportunityId,
            request.TargetStageKey,
            Reason = (request.Reason ?? request.StageTransitionNote)?.Trim(),
            PartyId = request.PartyId?.Trim(),
            AccountId = request.AccountId?.Trim(),
            request.EstimatedAmount,
            request.TargetCloseDate,
            PrimaryContactRole = request.PrimaryContactRole?.Trim(),
            request.SolutionFitConfirmed
        };
        var json = JsonSerializer.Serialize(canonical);
        return CrmIdempotencyHelper.ComputeSha256(json);
    }

    private static bool TryMatchConfiguredWorkflowTransition(
        string? transitionsJson,
        string fromStageKey,
        string toStageKey,
        out string? requiredPermission,
        out bool promptForComment,
        out bool isLocked,
        out IReadOnlyList<string> catalogRuleKeys)
    {
        requiredPermission = null;
        promptForComment = false;
        isLocked = false;
        catalogRuleKeys = Array.Empty<string>();
        if (string.IsNullOrWhiteSpace(transitionsJson))
        {
            return false;
        }

        try
        {
            using var doc = JsonDocument.Parse(transitionsJson);
            if (doc.RootElement.ValueKind != JsonValueKind.Array)
            {
                return false;
            }

            var matchedWildcard = false;
            string? wildcardPermission = null;
            var wildcardPromptForComment = false;
            var wildcardLocked = false;
            List<string>? wildcardRules = null;

            foreach (var elem in doc.RootElement.EnumerateArray())
            {
                var from = elem.TryGetProperty("fromStageKey", out var fProp) && fProp.ValueKind == JsonValueKind.String ? fProp.GetString() : null;
                var to = elem.TryGetProperty("toStageKey", out var tProp) && tProp.ValueKind == JsonValueKind.String ? tProp.GetString() : null;
                var fromKeys = new List<string>();
                if (!string.IsNullOrWhiteSpace(from))
                {
                    fromKeys.Add(from);
                }
                if (elem.TryGetProperty("fromStageKeys", out var fArr) && fArr.ValueKind == JsonValueKind.Array)
                {
                    foreach (var item in fArr.EnumerateArray())
                    {
                        if (item.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(item.GetString()))
                        {
                            fromKeys.Add(item.GetString()!);
                        }
                    }
                }
                if (fromKeys.Count == 0 || string.IsNullOrWhiteSpace(to))
                {
                    continue;
                }

                var isFromWildcard = fromKeys.Any(k =>
                    string.Equals(k, "*", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(k, "any", StringComparison.OrdinalIgnoreCase));
                var isToWildcard = string.Equals(to, "*", StringComparison.OrdinalIgnoreCase) ||
                                   string.Equals(to, "any", StringComparison.OrdinalIgnoreCase);

                var isFromMatch = isFromWildcard || fromKeys.Any(k => string.Equals(k, fromStageKey, StringComparison.OrdinalIgnoreCase));
                var isToMatch = isToWildcard || string.Equals(to, toStageKey, StringComparison.OrdinalIgnoreCase);
                if (!isFromMatch || !isToMatch)
                {
                    continue;
                }

                string? elemPerm = null;
                var elemPrompt = false;
                var elemLocked = false;
                if (elem.TryGetProperty("rules", out var rules) && rules.ValueKind == JsonValueKind.Object)
                {
                    if (rules.TryGetProperty("requiredPermission", out var permProp) && permProp.ValueKind == JsonValueKind.String)
                    {
                        elemPerm = permProp.GetString();
                    }
                    if (rules.TryGetProperty("promptForComment", out var commentProp) && commentProp.ValueKind is JsonValueKind.True or JsonValueKind.False)
                    {
                        elemPrompt = commentProp.GetBoolean();
                    }
                    if (rules.TryGetProperty("allowRollback", out var rollbackProp) && rollbackProp.ValueKind == JsonValueKind.False)
                    {
                        elemLocked = true;
                    }
                }

                var elemCatalogRules = new List<string>();
                if (elem.TryGetProperty("catalogRules", out var catArr) && catArr.ValueKind == JsonValueKind.Array)
                {
                    foreach (var ruleItem in catArr.EnumerateArray())
                    {
                        if (ruleItem.TryGetProperty("ruleTypeKey", out var rtkProp) && rtkProp.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(rtkProp.GetString()))
                        {
                            elemCatalogRules.Add(rtkProp.GetString()!);
                        }
                    }
                }

                if (!isFromWildcard && !isToWildcard)
                {
                    requiredPermission = elemPerm;
                    promptForComment = elemPrompt;
                    isLocked = elemLocked;
                    catalogRuleKeys = elemCatalogRules;
                    return true;
                }

                if (!matchedWildcard)
                {
                    matchedWildcard = true;
                    wildcardPermission = elemPerm;
                    wildcardPromptForComment = elemPrompt;
                    wildcardLocked = elemLocked;
                    wildcardRules = elemCatalogRules;
                }
            }

            if (matchedWildcard)
            {
                requiredPermission = wildcardPermission;
                promptForComment = wildcardPromptForComment;
                isLocked = wildcardLocked;
                catalogRuleKeys = wildcardRules ?? (IReadOnlyList<string>)Array.Empty<string>();
                return true;
            }
        }
        catch (JsonException)
        {
            // Ignore malformed transitions JSON
        }

        return false;
    }
}

