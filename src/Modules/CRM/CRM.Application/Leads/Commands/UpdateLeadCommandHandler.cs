using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using CRM.Application.Abstractions;
using CRM.Application.Authorization;
using CRM.Application.Common;
using CRM.Application.Leads.DTOs;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;

namespace CRM.Application.Leads.Commands;

/// <summary>
/// Handles updating a CRM lead with optimistic concurrency, terminal status protection,
/// durable idempotency, and D4 Row-Level Security.
/// </summary>
public sealed class UpdateLeadCommandHandler : IRequestHandler<UpdateLeadCommand, Result<CrmLeadDto>>
{
    public const string OperationKey = "crm.leads.update";

    private readonly ICrmLeadRepository _leadRepository;
    private readonly ICRMUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly ICrmRecordVisibilityPolicy _visibilityPolicy;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver;
    private readonly ICrmIdempotencyStore? _idempotencyStore;
    private readonly ICrmOpportunityRepository? _opportunityRepository;
    private readonly ICrmPipelineRepository? _pipelineRepository;

    public UpdateLeadCommandHandler(
        ICrmLeadRepository leadRepository,
        ICRMUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ICrmRecordVisibilityPolicy visibilityPolicy,
        IIdEncryptionService idEncryption,
        IRestrictedFieldsResolver restrictedFieldsResolver,
        ICrmIdempotencyStore? idempotencyStore = null,
        ICrmOpportunityRepository? opportunityRepository = null,
        ICrmPipelineRepository? pipelineRepository = null)
    {
        _leadRepository = leadRepository;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _visibilityPolicy = visibilityPolicy;
        _idEncryption = idEncryption;
        _restrictedFieldsResolver = restrictedFieldsResolver;
        _idempotencyStore = idempotencyStore;
        _opportunityRepository = opportunityRepository;
        _pipelineRepository = pipelineRepository;
    }

    public async Task<Result<CrmLeadDto>> Handle(UpdateLeadCommand request, CancellationToken ct)
    {
        var tenantId = _currentUser.EffectiveTenantId;
        if (!tenantId.HasValue || tenantId.Value == Guid.Empty)
        {
            return Error.Forbidden("CRM_TENANT_CONTEXT_REQUIRED", "A valid tenant context is required.");
        }

        var callerUserId = _currentUser.Id;
        if (!callerUserId.HasValue || callerUserId.Value == Guid.Empty)
        {
            return Error.Unauthorized("NotAuthenticated", "An authenticated user context is required.");
        }

        var decryptedId = _idEncryption.TryDecrypt(request.LeadId);
        if (!decryptedId.HasValue || decryptedId.Value == Guid.Empty)
        {
            return Error.NotFound("NotFound", "Lead was not found.");
        }

        string keyHash = string.Empty;
        string payloadHash = string.Empty;
        if (!string.IsNullOrWhiteSpace(request.IdempotencyKey))
        {
            var trimmedKey = request.IdempotencyKey.Trim();
            if (trimmedKey.Length > 255)
            {
                return Error.Validation("CRM_VALIDATION_FAILED", "IdempotencyKey cannot exceed 255 characters.");
            }

            keyHash = CrmIdempotencyHelper.ComputeSha256(trimmedKey);
            payloadHash = ComputePayloadHash(decryptedId.Value, request);

            if (_idempotencyStore is not null)
            {
                var existingReceipt = await _idempotencyStore.GetReceiptAsync(
                    tenantId.Value,
                    OperationKey,
                    keyHash,
                    ct);

                if (existingReceipt is not null)
                {
                    if (!CrmIdempotencyHelper.HashesMatch(existingReceipt.PayloadHash, payloadHash))
                    {
                        return CrmIdempotencyHelper.PayloadMismatchError();
                    }

                    return await RehydrateReplayResponseAsync(existingReceipt, decryptedId.Value, ct);
                }
            }
        }

        var lead = await _leadRepository.GetByIdWithTrackingAsync(decryptedId.Value, ct)
                   ?? await _leadRepository.GetByIdAsync(decryptedId.Value, ct);
        if (lead == null || lead.IsDeleted)
        {
            return Error.NotFound("NotFound", "Lead was not found.");
        }

        var callerTeamIds = Array.Empty<Guid>();
        var canView = await _visibilityPolicy.CanViewRecordAsync(
            lead,
            tenantId.Value,
            callerUserId.Value,
            callerTeamIds,
            DateTime.UtcNow,
            CrmGrantEntityType.Lead,
            ct);

        if (!canView)
        {
            return Error.NotFound("NotFound", "Lead was not found.");
        }

        // Terminal state & conversion rollback guard
        if (request.TargetStatus is LeadStatus.Converted or LeadStatus.Disqualified)
        {
            return Error.Validation(
                "CRM_VALIDATION_FAILED",
                "Cannot transition lead directly to Converted or Disqualified via update; use the dedicated convert or qualify endpoints.");
        }

        if (request.EstimatedValue.HasValue && request.EstimatedValue.Value < 0m)
        {
            return Error.Validation("CRM_VALIDATION_FAILED", "Estimated value cannot be negative.");
        }

        var isReopeningDisqualified = lead.Status == LeadStatus.Disqualified &&
                                      (request.TargetStatus is LeadStatus.New or LeadStatus.Working or LeadStatus.Qualified || request.MarkWorking);
        var isRevertingConverted = lead.Status == LeadStatus.Converted &&
                                   (request.TargetStatus is LeadStatus.New or LeadStatus.Working or LeadStatus.Qualified || request.MarkWorking);

        if (lead.Status == LeadStatus.Converted && !isRevertingConverted)
        {
            return Error.Conflict("CRM_LEAD_ALREADY_TERMINAL", "Terminal leads cannot be modified.");
        }

        if (lead.Status == LeadStatus.Disqualified && !isReopeningDisqualified)
        {
            return Error.Conflict("CRM_LEAD_ALREADY_TERMINAL", "Terminal leads cannot be modified.");
        }

        if (isRevertingConverted && _opportunityRepository == null && lead.ConvertedOpportunityId.HasValue)
        {
            return Error.Conflict("CRM_LEAD_ALREADY_TERMINAL", "Terminal leads cannot be modified.");
        }

        // Optimistic concurrency check
        if (string.IsNullOrWhiteSpace(request.ExpectedRowVersion))
        {
            return Error.Validation("CRM_VALIDATION_FAILED", "ExpectedRowVersion is required for concurrency control.");
        }

        var currentBase64 = lead.RowVersion != null ? Convert.ToBase64String(lead.RowVersion) : string.Empty;
        if (!string.Equals(currentBase64, request.ExpectedRowVersion, StringComparison.Ordinal))
        {
            return Error.Conflict("CRM_CONCURRENCY_CONFLICT", "The lead was modified by another operation.");
        }

        if (isRevertingConverted && lead.ConvertedOpportunityId.HasValue && _opportunityRepository != null)
        {
            var opportunity = await _opportunityRepository.GetByIdWithTrackingAsync(lead.ConvertedOpportunityId.Value, ct)
                              ?? await _opportunityRepository.GetByIdAsync(lead.ConvertedOpportunityId.Value, ct);
            if (opportunity != null && !opportunity.IsDeleted)
            {
                var pipeline = _pipelineRepository != null
                    ? (await _pipelineRepository.GetByIdWithStagesAsync(opportunity.PipelineId, ct)
                       ?? await _pipelineRepository.EnsureDefaultPipelineAsync(ct))
                    : null;
                var orderedStages = pipeline?.Stages.OrderBy(s => s.SortOrder).ToList();
                var initialStageKey = orderedStages?.FirstOrDefault()?.StageKey ?? "default.discovery";
                var isAtInitialStage = string.Equals(opportunity.StageKey, initialStageKey, StringComparison.OrdinalIgnoreCase);

                if (opportunity.Status != OpportunityStatus.Open || !isAtInitialStage)
                {
                    return Error.Conflict(
                        "CRM_LEAD_CONVERTED_DEAL_PROGRESSED",
                        $"Cannot revert lead from Converted because the linked deal '{opportunity.Title}' has already progressed to stage '{opportunity.StageLabelEnSnapshot}' ({opportunity.Status}).");
                }

                opportunity.IsDeleted = true;
                opportunity.AdvanceRowVersion();
            }
        }

        // Apply mutations
        if (request.Title != null) lead.Title = request.Title.Trim();
        if (request.FirstName != null) lead.FirstName = request.FirstName.Trim();
        if (request.LastName != null) lead.LastName = request.LastName.Trim();
        if (request.CompanyName != null) lead.CompanyName = request.CompanyName.Trim();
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

        if (request.SubmissionMessage != null) lead.SubmissionMessage = request.SubmissionMessage.Trim();
        if (request.SourceCode != null)
        {
            lead.SourceCode = request.SourceCode.Trim();
            lead.Source = request.SourceCode.Trim();
        }
        else if (request.Source != null)
        {
            lead.Source = request.Source.Trim();
        }

        if (request.SourceReference != null) lead.SourceReference = request.SourceReference.Trim();
        if (request.EstimatedValue.HasValue) lead.EstimatedValue = request.EstimatedValue.Value;
        if (request.Currency != null) lead.Currency = request.Currency.Trim().ToUpperInvariant();
        if (request.Notes != null) lead.Notes = request.Notes.Trim();

        if (isRevertingConverted)
        {
            var revertTarget = request.TargetStatus ?? (request.MarkWorking ? LeadStatus.Working : LeadStatus.Qualified);
            lead.RevertConversion(revertTarget, callerUserId.Value, request.Notes?.Trim());
        }
        else if (request.TargetStatus is LeadStatus.New or LeadStatus.Working or LeadStatus.Qualified)
        {
            lead.TransitionStage(request.TargetStatus.Value);
        }
        else if (request.MarkWorking)
        {
            lead.MarkWorking();
        }

        lead.RowVersion = Guid.NewGuid().ToByteArray();

        var restrictedFields = await _restrictedFieldsResolver.GetRestrictedFieldsAsync("crm.leads", ct);
        var responseDto = CrmLeadDtoMapper.MapToDto(lead, restrictedFields, _idEncryption, isReplay: false);

        if (!string.IsNullOrEmpty(keyHash) && _idempotencyStore is not null)
        {
            var replayDto = CrmLeadDtoMapper.MapToDto(lead, restrictedFields, _idEncryption, isReplay: true);
            var receipt = new CrmIdempotencyReceipt
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId.Value,
                OperationKey = OperationKey,
                IdempotencyKeyHash = keyHash,
                PayloadHash = payloadHash,
                TargetEntityId = lead.Id,
                StatusCode = 200,
                ResponsePayloadJson = CrmIdempotencyHelper.SerializeSnapshot(replayDto),
                ExpiresAtUtc = DateTime.UtcNow.AddHours(24),
                ReplayCount = 0
            };
            _idempotencyStore.AddReceipt(receipt);
        }

        var raceOutcome = await CrmIdempotencyHelper.SaveWithRaceRecoveryAsync(
            _unitOfWork,
            _idempotencyStore,
            tenantId.Value,
            OperationKey,
            keyHash,
            payloadHash,
            winningReceipt => RehydrateReplayResponseAsync(winningReceipt, decryptedId.Value, ct),
            ct);

        if (raceOutcome.HasValue)
        {
            return raceOutcome.Value;
        }

        return responseDto;
    }

    private async Task<Result<CrmLeadDto>> RehydrateReplayResponseAsync(
        CrmIdempotencyReceipt receipt,
        Guid fallbackLeadId,
        CancellationToken ct)
    {
        if (_idempotencyStore is not null)
        {
            await _idempotencyStore.UpdateReplayAsync(receipt.Id, DateTime.UtcNow, ct);
        }

        var cachedDto = CrmIdempotencyHelper.TryDeserializeSnapshot<CrmLeadDto>(receipt.ResponsePayloadJson);
        if (cachedDto is not null)
        {
            return Result.Replay(cachedDto with { IsReplay = true });
        }

        var targetId = receipt.TargetEntityId ?? fallbackLeadId;
        var existingLead = await _leadRepository.GetByIdAsync(targetId, ct);
        if (existingLead is not null)
        {
            var restrictedFields = await _restrictedFieldsResolver.GetRestrictedFieldsAsync("crm.leads", ct);
            return Result.Replay(CrmLeadDtoMapper.MapToDto(existingLead, restrictedFields, _idEncryption, isReplay: true));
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
            request.EstimatedValue?.ToString("G29", System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty,
            request.Currency?.Trim().ToUpperInvariant() ?? string.Empty,
            request.Notes?.Trim() ?? string.Empty,
            request.MarkWorking ? "1" : "0",
            request.TargetStatus?.ToString() ?? string.Empty);

        return CrmIdempotencyHelper.ComputeSha256(raw);
    }
}
