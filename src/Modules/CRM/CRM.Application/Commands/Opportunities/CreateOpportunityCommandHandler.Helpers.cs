using System.Text.Json;
using Core.Application.Common;
using CRM.Application.Abstractions;
using CRM.Application.Commands.Pipelines;
using CRM.Application.Common;
using CRM.Application.DTOs.Opportunities;
using CRM.Application.Mapping;
using CRM.Domain.Entities;
using CRM.Domain.Enums;

namespace CRM.Application.Commands.Opportunities;

/// <summary>
/// Validation and idempotency replay helpers for <see cref="CreateOpportunityCommandHandler"/>.
/// </summary>
public sealed partial class CreateOpportunityCommandHandler
{
    private static Result ValidateTraversedExitFields(
        CreateOpportunityCommand request,
        CrmPipeline pipeline,
        int targetSortOrder,
        Guid? canonicalContactId
    )
    {
        var priorStages = pipeline
            .Stages.Where(s =>
                s.SortOrder < targetSortOrder
                && !string.IsNullOrWhiteSpace(s.RequiredExitFieldsJson)
            )
            .OrderBy(s => s.SortOrder);

        foreach (var priorStage in priorStages)
        {
            try
            {
                var exitFields = JsonSerializer.Deserialize<List<string>>(
                    priorStage.RequiredExitFieldsJson!
                );
                if (exitFields is { Count: > 0 })
                {
                    foreach (var field in exitFields)
                    {
                        if (
                            string.Equals(field, "canonicalContactId", StringComparison.OrdinalIgnoreCase)
                            && !canonicalContactId.HasValue
                        )
                        {
                            return Error.Validation(
                                "CRM_OPPORTUNITY_CONTACT_REQUIRED",
                                $"A verified Account or Contact must be linked before exiting stage '{priorStage.LabelEn}'."
                            );
                        }

                        if (
                            string.Equals(
                                field,
                                "estimatedAmount",
                                StringComparison.OrdinalIgnoreCase
                            )
                            && request.EstimatedAmount <= 0m
                        )
                        {
                            return Error.Validation(
                                "CRM_STAGE_EXIT_FIELD_REQUIRED",
                                $"Estimated Deal Amount is required before exiting stage '{priorStage.LabelEn}'."
                            );
                        }

                        if (
                            string.Equals(
                                field,
                                "targetCloseDate",
                                StringComparison.OrdinalIgnoreCase
                            ) && !request.TargetCloseDate.HasValue
                        )
                        {
                            return Error.Validation(
                                "CRM_STAGE_EXIT_FIELD_REQUIRED",
                                $"Target Close Date is required before exiting stage '{priorStage.LabelEn}'."
                            );
                        }

                        if (
                            string.Equals(
                                field,
                                "primaryContactRole",
                                StringComparison.OrdinalIgnoreCase
                            )
                        )
                        {
                            return Error.Validation(
                                "CRM_STAGE_EXIT_FIELD_REQUIRED",
                                $"Primary Contact Role is required before exiting stage '{priorStage.LabelEn}'."
                            );
                        }

                        if (
                            string.Equals(
                                field,
                                "solutionFitConfirmed",
                                StringComparison.OrdinalIgnoreCase
                            )
                        )
                        {
                            return Error.Validation(
                                "CRM_STAGE_EXIT_FIELD_REQUIRED",
                                $"Solution Fit Confirmed is required before exiting stage '{priorStage.LabelEn}'."
                            );
                        }
                    }
                }
            }
            catch (JsonException)
            {
                // Ignore malformed JSON in legacy stage rows
            }
        }

        return Result.Success();
    }

    private async Task EnsureOpportunityContactCorrelationAsync(
        Guid tenantId,
        Guid opportunityId,
        Guid? canonicalContactId,
        CancellationToken ct
    )
    {
        if (!canonicalContactId.HasValue)
        {
            return;
        }

        var hasOppCorrelation = await _correlationRepository.ExistsAsync(
            "crm.opportunity",
            opportunityId,
            canonicalContactId.Value,
            "OpportunityContactLink",
            ct
        );

        if (!hasOppCorrelation)
        {
            await _correlationRepository.AddAsync(
                new CrmContactOperationCorrelation
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    CrmEntityType = "crm.opportunity",
                    CrmEntityId = opportunityId,
                    CanonicalContactId = canonicalContactId.Value,
                    CorrelationKind = "OpportunityContactLink",
                    CorrelatedAtUtc = DateTime.UtcNow,
                },
                ct
            );
        }
    }

    private async Task<Result<CrmOpportunityDto>> ReplayFromReceiptAsync(
        CrmIdempotencyReceipt existingReceipt,
        string payloadHash,
        Guid tenantId,
        Guid callerUserId,
        CancellationToken ct
    )
    {
        if (!CrmIdempotencyHelper.HashesMatch(existingReceipt.PayloadHash, payloadHash))
        {
            return CrmIdempotencyHelper.PayloadMismatchError();
        }

        if (!existingReceipt.TargetEntityId.HasValue)
        {
            return Error.NotFound("NotFound", "Opportunity was not found.");
        }

        var cachedOpportunity = await _opportunityRepository.GetByIdAsync(
            existingReceipt.TargetEntityId.Value,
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
            cachedOpportunity,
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
            cachedOpportunity,
            replayRestricted,
            _idEncryption,
            isReplay: true
        );
    }

    private static string ComputePayloadHash(CreateOpportunityCommand request)
    {
        var canonical = new
        {
            Title = request.Title.Trim(),
            request.EstimatedAmount,
            CurrencyCode = string.IsNullOrWhiteSpace(request.CurrencyCode)
                ? "SAR"
                : request.CurrencyCode.Trim().ToUpperInvariant(),
            TargetStageKey = request.TargetStageKey?.Trim(),
            request.TargetCloseDate,
            DealKind = request.DealKind.ToString(),
            request.CanonicalContactId,
            request.AccountId,
            request.LeadId,
            request.OwnerUserId,
            request.OwnerTeamId,
            DirectCreateSource = request.DirectCreateSource?.Trim(),
            DirectCreateRationale = request.DirectCreateRationale?.Trim(),
            PipelineId = request.PipelineId?.Trim(),
        };
        var json = JsonSerializer.Serialize(canonical);
        return CrmIdempotencyHelper.ComputeSha256(json);
    }

    private async Task<Result<CrmPipeline>> ResolveTargetPipelineAsync(
        string? rawPipelineId,
        Guid tenantId,
        Guid callerUserId,
        CancellationToken ct
    )
    {
        if (string.IsNullOrWhiteSpace(rawPipelineId))
        {
            return await _pipelineRepository.EnsureDefaultPipelineAsync(ct);
        }

        var requestedPipeline = await PipelineCommandResolutionHelper.ResolvePipelineAsync(
            _pipelineRepository,
            _idEncryption,
            rawPipelineId.Trim(),
            ct
        );
        if (
            requestedPipeline is null
            || requestedPipeline.IsDeleted
            || requestedPipeline.TenantId != tenantId
        )
        {
            return Error.NotFound("CRM_PIPELINE_NOT_FOUND", "Specified pipeline was not found.");
        }

        if (
            !string.Equals(requestedPipeline.EntityType, "deal", StringComparison.OrdinalIgnoreCase)
        )
        {
            return Error.Validation(
                "CRM_PIPELINE_ENTITY_MISMATCH",
                "Specified pipeline is not configured for opportunities."
            );
        }

        if (requestedPipeline.AccessMode == CrmPipelineAccessMode.Restricted)
        {
            var actionGrants = await _visibilityPolicy.ResolveActiveGrantsForActionsAsync(
                tenantId,
                callerUserId,
                DateTime.UtcNow,
                ["crm.opportunities.create"],
                CrmGrantEntityType.Opportunity,
                ct
            );
            if (
                !actionGrants.HasRestrictedPipelineOverride
                && (
                    actionGrants.AccessiblePipelineIds is null
                    || !actionGrants.AccessiblePipelineIds.Contains(requestedPipeline.Id)
                )
            )
            {
                return Error.Forbidden(
                    "CRM_FORBIDDEN",
                    "Creating opportunities in this Restricted pipeline requires Participant or Manager access."
                );
            }
        }

        return requestedPipeline;
    }
}
