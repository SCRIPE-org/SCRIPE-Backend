using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using CRM.Application.Abstractions;
using CRM.Application.Authorization;
using CRM.Application.Common;
using CRM.Application.DTOs.Leads;
using CRM.Application.Mapping;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;

namespace CRM.Application.Commands.Leads;

/// <summary>
/// Handles <see cref="QualifyLeadCommand"/> to qualify, disqualify, or revert a lead with idempotency support.
/// </summary>
public sealed class QualifyLeadCommandHandler
    : IRequestHandler<QualifyLeadCommand, Result<CrmLeadDto>>
{
    private readonly ICrmLeadRepository _leadRepository;
    private readonly ICRMUnitOfWork _unitOfWork;
    private readonly ICrmIdempotencyStore _idempotencyStore;
    private readonly ICurrentUser _currentUser;
    private readonly ICrmRecordVisibilityPolicy _visibilityPolicy;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver;
    private readonly ICrmOpportunityRepository? _opportunityRepository;
    private readonly ICrmPipelineRepository? _pipelineRepository;

    public QualifyLeadCommandHandler(
        ICrmLeadRepository leadRepository,
        ICRMUnitOfWork unitOfWork,
        ICrmIdempotencyStore idempotencyStore,
        ICurrentUser currentUser,
        ICrmRecordVisibilityPolicy visibilityPolicy,
        IIdEncryptionService idEncryption,
        IRestrictedFieldsResolver restrictedFieldsResolver,
        ICrmOpportunityRepository? opportunityRepository = null,
        ICrmPipelineRepository? pipelineRepository = null
    )
    {
        _leadRepository = leadRepository;
        _unitOfWork = unitOfWork;
        _idempotencyStore = idempotencyStore;
        _currentUser = currentUser;
        _visibilityPolicy = visibilityPolicy;
        _idEncryption = idEncryption;
        _restrictedFieldsResolver = restrictedFieldsResolver;
        _opportunityRepository = opportunityRepository;
        _pipelineRepository = pipelineRepository;
    }

    public async Task<Result<CrmLeadDto>> Handle(QualifyLeadCommand request, CancellationToken ct)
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

        var decryptedLeadId = _idEncryption.TryDecrypt(request.LeadId);
        if (!decryptedLeadId.HasValue || decryptedLeadId.Value == Guid.Empty)
        {
            return Error.NotFound("NotFound", "Lead was not found.");
        }

        var leadId = decryptedLeadId.Value;

        if (string.IsNullOrWhiteSpace(request.IdempotencyKey))
        {
            return Error.Validation("CRM_IDEMPOTENCY_KEY_REQUIRED", "Idempotency key is required.");
        }

        var idempotencyKey = request.IdempotencyKey.Trim();
        if (idempotencyKey.Length < 8 || idempotencyKey.Length > 128)
        {
            return Error.Validation(
                "CRM_IDEMPOTENCY_KEY_INVALID",
                "Idempotency key must be between 8 and 128 characters."
            );
        }

        var idempotencyKeyHash = CRM.Application.Common.CrmIdempotencyHelper.ComputeSha256(
            idempotencyKey
        );
        var payloadHash = ComputePayloadHash(request);

        // Check for existing idempotency receipt
        var existingReceipt = await _idempotencyStore.GetReceiptAsync(
            tenantId.Value,
            "crm.leads.qualify",
            idempotencyKeyHash,
            ct
        );

        if (existingReceipt != null)
        {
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

            return await BuildReplayResponseAsync(
                existingReceipt,
                leadId,
                tenantId.Value,
                callerUserId.Value,
                ct
            );
        }

        var lead = await _leadRepository.GetByIdWithTrackingAsync(leadId, ct);
        if (lead == null || lead.IsDeleted || lead.TenantId != tenantId.Value)
        {
            return Error.NotFound("NotFound", "Lead was not found.");
        }

        var canView = await _visibilityPolicy.CanViewRecordAsync(
            lead,
            tenantId.Value,
            callerUserId.Value,
            Array.Empty<Guid>(),
            DateTime.UtcNow,
            CrmGrantEntityType.Lead,
            ct
        );

        if (!canView)
        {
            return Error.NotFound("NotFound", "Lead was not found.");
        }

        // Optimistic concurrency check
        if (!string.IsNullOrWhiteSpace(request.ExpectedRowVersion) && lead.RowVersion != null)
        {
            try
            {
                var expectedBytes = Convert.FromBase64String(request.ExpectedRowVersion);
                if (!expectedBytes.AsSpan().SequenceEqual(lead.RowVersion))
                {
                    return Error.Conflict(
                        "CRM_CONCURRENCY_CONFLICT",
                        "The record was modified by another user. Reload and review changes."
                    );
                }
            }
            catch (FormatException)
            {
                return Error.Conflict(
                    "CRM_CONCURRENCY_CONFLICT",
                    "Invalid expected row version token."
                );
            }
        }

        if (lead.Status == LeadStatus.Converted)
        {
            if (_opportunityRepository == null && lead.ConvertedOpportunityId.HasValue)
            {
                return Error.Conflict(
                    "CRM_LEAD_ALREADY_TERMINAL",
                    $"Cannot change state of lead in terminal state {lead.Status}."
                );
            }

            if (
                request.Decision == QualificationDecision.Disqualified
                && string.IsNullOrWhiteSpace(request.DisqualificationReasonCode)
            )
            {
                return Error.Validation(
                    "CRM_VALIDATION_FAILED",
                    "Disqualification reason code is required when disqualifying a lead."
                );
            }

            if (lead.ConvertedOpportunityId.HasValue && _opportunityRepository != null)
            {
                var opportunity =
                    await _opportunityRepository.GetByIdWithTrackingAsync(
                        lead.ConvertedOpportunityId.Value,
                        ct
                    )
                    ?? await _opportunityRepository.GetByIdAsync(
                        lead.ConvertedOpportunityId.Value,
                        ct
                    );
                if (opportunity != null && !opportunity.IsDeleted)
                {
                    var pipeline =
                        _pipelineRepository != null
                            ? (
                                await _pipelineRepository.GetByIdWithStagesAsync(
                                    opportunity.PipelineId,
                                    ct
                                ) ?? await _pipelineRepository.EnsureDefaultPipelineAsync(ct)
                            )
                            : null;
                    var orderedStages = pipeline?.Stages.OrderBy(s => s.SortOrder).ToList();
                    var initialStageKey =
                        orderedStages?.FirstOrDefault()?.StageKey ?? "default.discovery";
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
                }
            }

            var targetStatus =
                request.Decision == QualificationDecision.Disqualified
                    ? LeadStatus.Disqualified
                    : LeadStatus.Qualified;
            lead.RevertConversion(
                targetStatus,
                callerUserId.Value,
                request.QualificationNotes?.Trim(),
                request.DisqualificationReason ?? request.DisqualificationReasonCode,
                request.DisqualificationReasonCode?.Trim()
            );
        }
        else if (
            lead.Status == LeadStatus.Disqualified
            && request.Decision == QualificationDecision.Disqualified
        )
        {
            return Error.Conflict(
                "CRM_LEAD_ALREADY_TERMINAL",
                $"Cannot change state of lead in terminal state {lead.Status}."
            );
        }
        else if (request.Decision == QualificationDecision.Disqualified)
        {
            if (string.IsNullOrWhiteSpace(request.DisqualificationReasonCode))
            {
                return Error.Validation(
                    "CRM_VALIDATION_FAILED",
                    "Disqualification reason code is required when disqualifying a lead."
                );
            }

            lead.Disqualify(
                request.DisqualificationReason ?? request.DisqualificationReasonCode,
                request.DisqualificationReasonCode.Trim()
            );
            lead.QualificationNotes = request.QualificationNotes?.Trim() ?? lead.QualificationNotes;
        }
        else
        {
            lead.Qualify(callerUserId.Value, request.QualificationNotes?.Trim());
        }

        var restrictedFields = await _restrictedFieldsResolver.GetRestrictedFieldsAsync(
            "crm.leads",
            ct
        );
        var dto = CrmLeadDtoMapper.MapToDto(lead, restrictedFields, _idEncryption, isReplay: false);

        var receipt = new CrmIdempotencyReceipt
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId.Value,
            OperationKey = "crm.leads.qualify",
            IdempotencyKeyHash = idempotencyKeyHash,
            PayloadHash = payloadHash,
            TargetEntityId = lead.Id,
            StatusCode = 200,
            ResponsePayloadJson = CRM.Application.Common.CrmIdempotencyHelper.SerializeSnapshot(
                dto
            ),
            ExpiresAtUtc = DateTime.UtcNow.AddDays(30),
        };

        _idempotencyStore.AddReceipt(receipt);

        var (savedPrimary, winningReceipt, raceError) =
            await CRM.Application.Common.CrmIdempotencyHelper.SaveWithRaceRecoveryAsync(
                _unitOfWork,
                _idempotencyStore,
                tenantId.Value,
                "crm.leads.qualify",
                idempotencyKeyHash,
                payloadHash,
                ct
            );

        if (!savedPrimary)
        {
            if (raceError is not null)
                return raceError;

            if (winningReceipt is not null)
                return await BuildReplayResponseAsync(
                    winningReceipt,
                    leadId,
                    tenantId.Value,
                    callerUserId.Value,
                    ct
                );
        }

        return dto;
    }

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

    private static string ComputePayloadHash(QualifyLeadCommand request)
    {
        var canonical = new
        {
            request.LeadId,
            Decision = request.Decision.ToString(),
            DisqualificationReasonCode = request.DisqualificationReasonCode?.Trim(),
            DisqualificationReason = request.DisqualificationReason?.Trim(),
            QualificationNotes = request.QualificationNotes?.Trim(),
        };
        var json = JsonSerializer.Serialize(canonical);
        return CRM.Application.Common.CrmIdempotencyHelper.ComputeSha256(json);
    }
}
