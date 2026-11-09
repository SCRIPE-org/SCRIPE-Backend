using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Crm;
using Core.Application.Common;
using CRM.Application.Abstractions;
using CRM.Application.Authorization;
using CRM.Application.Common;
using CRM.Application.DTOs.Leads;
using CRM.Application.DTOs.Opportunities;
using CRM.Application.Mapping;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;

namespace CRM.Application.Commands.Leads;

/// <summary>
/// Handler for <see cref="ConvertLeadToOpportunityCommand"/> that converts a qualified or active lead into an opportunity, account, and contact.
/// </summary>
public sealed partial class ConvertLeadToOpportunityCommandHandler
    : IRequestHandler<ConvertLeadToOpportunityCommand, Result<ConvertLeadResultDto>>
{
    private readonly ICrmLeadRepository _leadRepository;
    private readonly ICrmOpportunityRepository _opportunityRepository;
    private readonly ICrmPipelineRepository _pipelineRepository;
    private readonly ICrmAccountPartyRefRepository _accountPartyRefRepository;
    private readonly ICrmContactPartyRefRepository _contactPartyRefRepository;
    private readonly ICrmPartyOperationCorrelationRepository _correlationRepository;
    private readonly ICRMUnitOfWork _unitOfWork;
    private readonly ICrmIdempotencyStore _idempotencyStore;
    private readonly ICurrentUser _currentUser;
    private readonly ICrmRecordVisibilityPolicy _visibilityPolicy;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver;
    private readonly ICrmPartyWriteFacade? _partyWriteFacade;

    /// <summary>
    /// Initializes a new instance of the <see cref="ConvertLeadToOpportunityCommandHandler"/> class.
    /// </summary>
    public ConvertLeadToOpportunityCommandHandler(
        ICrmLeadRepository leadRepository,
        ICrmOpportunityRepository opportunityRepository,
        ICrmPipelineRepository pipelineRepository,
        ICrmAccountPartyRefRepository accountPartyRefRepository,
        ICrmContactPartyRefRepository contactPartyRefRepository,
        ICrmPartyOperationCorrelationRepository correlationRepository,
        ICRMUnitOfWork unitOfWork,
        ICrmIdempotencyStore idempotencyStore,
        ICurrentUser currentUser,
        ICrmRecordVisibilityPolicy visibilityPolicy,
        IIdEncryptionService idEncryption,
        IRestrictedFieldsResolver restrictedFieldsResolver,
        ICrmPartyWriteFacade? partyWriteFacade = null
    )
    {
        _leadRepository = leadRepository;
        _opportunityRepository = opportunityRepository;
        _pipelineRepository = pipelineRepository;
        _accountPartyRefRepository = accountPartyRefRepository;
        _contactPartyRefRepository = contactPartyRefRepository;
        _correlationRepository = correlationRepository;
        _unitOfWork = unitOfWork;
        _idempotencyStore = idempotencyStore;
        _currentUser = currentUser;
        _visibilityPolicy = visibilityPolicy;
        _idEncryption = idEncryption;
        _restrictedFieldsResolver = restrictedFieldsResolver;
        _partyWriteFacade = partyWriteFacade;
    }

    /// <summary>
    /// Executes the lead-to-opportunity conversion workflow with PartyKernel provisioning and stage exit gate enforcement.
    /// </summary>
    public async Task<Result<ConvertLeadResultDto>> Handle(
        ConvertLeadToOpportunityCommand request,
        CancellationToken ct
    )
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
        if (idempotencyKey.Length is < 8 or > 128)
        {
            return Error.Validation(
                "CRM_IDEMPOTENCY_KEY_INVALID",
                "Idempotency key must be between 8 and 128 characters."
            );
        }

        var idempotencyKeyHash = ComputeSha256(idempotencyKey);
        var payloadHash = ComputePayloadHash(request);

        var existingReceipt = await _idempotencyStore.GetReceiptAsync(
            tenantId.Value,
            "crm.leads.convert",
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

        if (lead.Status == LeadStatus.Converted)
        {
            return Error.Conflict("CRM_LEAD_ALREADY_TERMINAL", "Lead has already been converted.");
        }

        if (lead.Status == LeadStatus.Disqualified)
        {
            return Error.Conflict(
                "CRM_LEAD_ALREADY_TERMINAL",
                "Cannot convert a disqualified lead."
            );
        }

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

        if (request.EstimatedAmount < 0m)
        {
            return Error.Validation(
                "CRM_VALIDATION_FAILED",
                "Estimated amount cannot be negative."
            );
        }

        if (lead.Status is LeadStatus.New or LeadStatus.Working)
        {
            lead.Qualify(callerUserId.Value, "Qualified upon conversion to opportunity.");
        }

        var pipeline = await _pipelineRepository.EnsureDefaultPipelineAsync(ct);
        var hasExplicitTargetStage = !string.IsNullOrWhiteSpace(request.TargetStageKey);
        var targetStageKey = hasExplicitTargetStage
            ? request.TargetStageKey!.Trim()
            : "default.discovery";

        if (targetStageKey is "default.closed_won" or "default.closed_lost")
        {
            return Error.Validation(
                "CRM_STAGE_TERMINAL_USE_CLOSE_ENDPOINT",
                "Closed Won and Closed Lost are terminal outcomes, not active stages."
            );
        }

        var stage = hasExplicitTargetStage
            ? pipeline.Stages.FirstOrDefault(s => s.StageKey == targetStageKey)
            : (
                pipeline.Stages.FirstOrDefault(s => s.StageKey == targetStageKey)
                ?? pipeline.Stages.OrderBy(s => s.SortOrder).FirstOrDefault()
            );

        if (stage == null)
        {
            return Error.Validation(
                "CRM_VALIDATION_FAILED",
                $"Stage '{targetStageKey}' not found in default pipeline."
            );
        }

        await AutoProvisionPartiesForLeadAsync(lead, ct);

        var effectivePartyId =
            lead.VerifiedPartyId ?? lead.OrganizationPartyId ?? lead.PersonPartyId;
        var gateError = ValidateConversionStageGates(pipeline, stage, effectivePartyId, request);
        if (gateError is not null)
        {
            return gateError;
        }

        await EnsureAccountAndContactPartyRefsAsync(lead, tenantId.Value, callerUserId.Value, ct);

        var opportunity = await CreateAndPersistConvertedOpportunityAsync(
            lead,
            pipeline,
            stage,
            request,
            tenantId.Value,
            callerUserId.Value,
            ct
        );

        var restrictedFields = await _restrictedFieldsResolver.GetRestrictedFieldsAsync(
            "crm.leads",
            ct
        );
        var resultLeadDto = CrmLeadDtoMapper.MapToDto(
            lead,
            restrictedFields,
            _idEncryption,
            isReplay: false
        );
        var resultOppDto = CrmOpportunityDtoMapper.MapToDto(
            opportunity,
            restrictedFields,
            _idEncryption,
            isReplay: false
        );
        var responseDto = new ConvertLeadResultDto(resultLeadDto, resultOppDto);

        var receipt = new CrmIdempotencyReceipt
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId.Value,
            OperationKey = "crm.leads.convert",
            IdempotencyKeyHash = idempotencyKeyHash,
            PayloadHash = payloadHash,
            TargetEntityId = lead.Id,
            StatusCode = 201,
            ResponsePayloadJson = CRM.Application.Common.CrmIdempotencyHelper.SerializeSnapshot(
                responseDto
            ),
            ExpiresAtUtc = DateTime.UtcNow.AddDays(30),
        };

        _idempotencyStore.AddReceipt(receipt);

        var (savedPrimary, winningReceipt, raceError) =
            await CRM.Application.Common.CrmIdempotencyHelper.SaveWithRaceRecoveryAsync(
                _unitOfWork,
                _idempotencyStore,
                tenantId.Value,
                "crm.leads.convert",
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

        return responseDto;
    }
}
