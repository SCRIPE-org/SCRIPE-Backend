using Core.Application.Common;
using CRM.Application.Common;
using CRM.Application.DTOs.Leads;
using CRM.Application.Mapping;
using CRM.Domain.Entities;
using CRM.Domain.Enums;

namespace CRM.Application.Commands.Leads;

/// <summary>
/// Field mutation, conversion rollback, idempotent replay, and payload hashing helpers for <see cref="UpdateLeadCommandHandler"/>.
/// </summary>
public sealed partial class UpdateLeadCommandHandler
{
    private async Task<Error?> TryRollbackConvertedOpportunityAsync(
        Guid convertedOpportunityId,
        CancellationToken ct
    )
    {
        var opportunity =
            await _opportunityRepository!.GetByIdWithTrackingAsync(convertedOpportunityId, ct)
            ?? await _opportunityRepository.GetByIdAsync(convertedOpportunityId, ct);
        if (opportunity == null || opportunity.IsDeleted)
        {
            return null;
        }

        var pipeline =
            _pipelineRepository != null
                ? (
                    await _pipelineRepository.GetByIdWithStagesAsync(opportunity.PipelineId, ct)
                    ?? await _pipelineRepository.EnsureDefaultPipelineAsync(ct)
                )
                : null;
        var orderedStages = pipeline?.Stages.OrderBy(s => s.SortOrder).ToList();
        var initialStageKey = orderedStages?.FirstOrDefault()?.StageKey ?? "default.discovery";
        var isAtInitialStage = string.Equals(
            opportunity.StageKey,
            initialStageKey,
            StringComparison.OrdinalIgnoreCase
        );

        if (opportunity.Status != OpportunityStatus.Open || !isAtInitialStage)
        {
            return Error.Conflict(
                "CRM_LEAD_CONVERTED_DEAL_PROGRESSED",
                $"Cannot revert lead from Converted because the linked deal '{opportunity.Title}' has already progressed to stage '{opportunity.StageLabelEnSnapshot}' ({opportunity.Status})."
            );
        }

        opportunity.IsDeleted = true;
        opportunity.AdvanceRowVersion();
        return null;
    }

    private static void ApplyLeadFieldMutations(
        CrmLead lead,
        UpdateLeadCommand request,
        Guid callerUserId,
        bool isRevertingConverted
    )
    {
        if (request.Title != null)
            lead.Title = request.Title.Trim();
        if (request.FirstName != null)
            lead.FirstName = request.FirstName.Trim();
        if (request.LastName != null)
            lead.LastName = request.LastName.Trim();
        if (request.CompanyName != null)
            lead.CompanyName = request.CompanyName.Trim();
        if (request.SubmissionCompanyName != null)
        {
            lead.SubmissionCompanyName = request.SubmissionCompanyName.Trim();
            lead.CompanyName = request.SubmissionCompanyName.Trim();
        }
        if (request.SubmissionContactName != null)
        {
            lead.SubmissionContactName = request.SubmissionContactName.Trim();
        }
        if (request.SubmissionEmail != null)
        {
            lead.SubmissionEmail = request.SubmissionEmail.Trim().ToLowerInvariant();
            lead.Email = request.SubmissionEmail.Trim().ToLowerInvariant();
        }
        else if (request.Email != null)
        {
            lead.Email = request.Email.Trim().ToLowerInvariant();
        }

        if (request.SubmissionPhone != null)
        {
            lead.SubmissionPhone = request.SubmissionPhone.Trim();
            lead.Phone = request.SubmissionPhone.Trim();
        }
        else if (request.Phone != null)
        {
            lead.Phone = request.Phone.Trim();
        }

        if (request.SubmissionMessage != null)
            lead.SubmissionMessage = request.SubmissionMessage.Trim();
        if (request.SourceCode != null)
        {
            lead.SourceCode = request.SourceCode.Trim();
            lead.Source = request.SourceCode.Trim();
        }
        else if (request.Source != null)
        {
            lead.Source = request.Source.Trim();
        }

        if (request.SourceReference != null)
            lead.SourceReference = request.SourceReference.Trim();
        if (request.EstimatedValue.HasValue)
            lead.EstimatedValue = request.EstimatedValue.Value;
        if (request.Currency != null)
            lead.Currency = request.Currency.Trim().ToUpperInvariant();
        if (request.Notes != null)
            lead.Notes = request.Notes.Trim();

        if (isRevertingConverted)
        {
            var revertTarget =
                request.TargetStatus
                ?? (request.MarkWorking ? LeadStatus.Working : LeadStatus.Qualified);
            lead.RevertConversion(revertTarget, callerUserId, request.Notes?.Trim());
        }
        else if (
            request.TargetStatus is LeadStatus.New or LeadStatus.Working or LeadStatus.Qualified
        )
        {
            lead.TransitionStage(request.TargetStatus.Value);
        }
        else if (request.MarkWorking)
        {
            lead.MarkWorking();
        }

        lead.RowVersion = Guid.NewGuid().ToByteArray();
    }

    private async Task<Result<CrmLeadDto>> RehydrateReplayResponseAsync(
        CrmIdempotencyReceipt receipt,
        Guid fallbackLeadId,
        CancellationToken ct
    )
    {
        if (_idempotencyStore is not null)
        {
            await _idempotencyStore.UpdateReplayAsync(receipt.Id, DateTime.UtcNow, ct);
        }

        var cachedDto = CrmIdempotencyHelper.TryDeserializeSnapshot<CrmLeadDto>(
            receipt.ResponsePayloadJson
        );
        if (cachedDto is not null)
        {
            return Result.Replay(cachedDto with { IsReplay = true });
        }

        var targetId = receipt.TargetEntityId ?? fallbackLeadId;
        var existingLead = await _leadRepository.GetByIdAsync(targetId, ct);
        if (existingLead is not null)
        {
            var restrictedFields = await _restrictedFieldsResolver.GetRestrictedFieldsAsync(
                "crm.leads",
                ct
            );
            return Result.Replay(
                CrmLeadDtoMapper.MapToDto(
                    existingLead,
                    restrictedFields,
                    _idEncryption,
                    isReplay: true
                )
            );
        }

        return Error.NotFound("NotFound", "Lead was not found.");
    }

    private static string ComputePayloadHash(Guid leadId, UpdateLeadCommand request)
    {
        var raw = string.Join(
            "|",
            leadId.ToString("N"),
            request.Title?.Trim() ?? string.Empty,
            request.FirstName?.Trim() ?? string.Empty,
            request.LastName?.Trim() ?? string.Empty,
            request.SubmissionCompanyName?.Trim() ?? string.Empty,
            request.SubmissionContactName?.Trim() ?? string.Empty,
            request.CompanyName?.Trim() ?? string.Empty,
            request.Email?.Trim().ToLowerInvariant() ?? string.Empty,
            request.SubmissionEmail?.Trim().ToLowerInvariant() ?? string.Empty,
            request.Phone?.Trim() ?? string.Empty,
            request.SubmissionPhone?.Trim() ?? string.Empty,
            request.SubmissionMessage?.Trim() ?? string.Empty,
            request.Source?.Trim() ?? string.Empty,
            request.SourceCode?.Trim() ?? string.Empty,
            request.SourceReference?.Trim() ?? string.Empty,
            request.EstimatedValue?.ToString(
                "G29",
                System.Globalization.CultureInfo.InvariantCulture
            ) ?? string.Empty,
            request.Currency?.Trim().ToUpperInvariant() ?? string.Empty,
            request.Notes?.Trim() ?? string.Empty,
            request.MarkWorking ? "1" : "0",
            request.TargetStatus?.ToString() ?? string.Empty
        );

        return CrmIdempotencyHelper.ComputeSha256(raw);
    }
}
