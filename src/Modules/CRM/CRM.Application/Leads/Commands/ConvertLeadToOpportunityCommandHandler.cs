using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Crm;
using Core.Application.Common;
using CRM.Application.Abstractions;
using CRM.Application.Authorization;
using CRM.Application.Leads.DTOs;
using CRM.Application.Opportunities.DTOs;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;

namespace CRM.Application.Leads.Commands;

public sealed class ConvertLeadToOpportunityCommandHandler : IRequestHandler<ConvertLeadToOpportunityCommand, Result<ConvertLeadResultDto>>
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
        ICrmPartyWriteFacade? partyWriteFacade = null)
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

    public async Task<Result<ConvertLeadResultDto>> Handle(ConvertLeadToOpportunityCommand request, CancellationToken ct)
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

        if (!_currentUser.IsSystemProtectedAdmin && !_currentUser.HasPermission("crm.opportunities.create"))
        {
            return Error.Forbidden("CRM_FORBIDDEN", "Missing required permission: crm.opportunities.create.");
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
            return Error.Validation("CRM_IDEMPOTENCY_KEY_INVALID", "Idempotency key must be between 8 and 128 characters.");
        }

        var idempotencyKeyHash = ComputeSha256(idempotencyKey);
        var payloadHash = ComputePayloadHash(request);

        // Check for existing idempotency receipt
        var existingReceipt = await _idempotencyStore.GetReceiptAsync(
            tenantId.Value,
            "crm.leads.convert",
            idempotencyKeyHash,
            ct);

        if (existingReceipt != null)
        {
            if (!CRM.Application.Common.CrmIdempotencyHelper.HashesMatch(existingReceipt.PayloadHash, payloadHash))
            {
                return Error.Conflict("CRM_IDEMPOTENCY_KEY_PAYLOAD_MISMATCH", "An idempotency key collision with mismatched payload was detected.");
            }

            return await BuildReplayResponseAsync(existingReceipt, leadId, tenantId.Value, callerUserId.Value, ct);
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
            ct);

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
            return Error.Conflict("CRM_LEAD_ALREADY_TERMINAL", "Cannot convert a disqualified lead.");
        }

        // Optimistic concurrency check
        if (!string.IsNullOrWhiteSpace(request.ExpectedRowVersion) && lead.RowVersion != null)
        {
            try
            {
                var expectedBytes = Convert.FromBase64String(request.ExpectedRowVersion);
                if (!expectedBytes.AsSpan().SequenceEqual(lead.RowVersion))
                {
                    return Error.Conflict("CRM_CONCURRENCY_CONFLICT", "The record was modified by another user. Reload and review changes.");
                }
            }
            catch (FormatException)
            {
                return Error.Conflict("CRM_CONCURRENCY_CONFLICT", "Invalid expected row version token.");
            }
        }

        if (request.EstimatedAmount < 0m)
        {
            return Error.Validation("CRM_VALIDATION_FAILED", "Estimated amount cannot be negative.");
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
            return Error.Validation("CRM_STAGE_TERMINAL_USE_CLOSE_ENDPOINT", "Closed Won and Closed Lost are terminal outcomes, not active stages.");
        }

        var stage = hasExplicitTargetStage
            ? pipeline.Stages.FirstOrDefault(s => s.StageKey == targetStageKey)
            : (pipeline.Stages.FirstOrDefault(s => s.StageKey == targetStageKey)
               ?? pipeline.Stages.OrderBy(s => s.SortOrder).FirstOrDefault());

        if (stage == null)
        {
            return Error.Validation("CRM_VALIDATION_FAILED", $"Stage '{targetStageKey}' not found in default pipeline.");
        }

        // Auto-provision missing Organization / Person Party from lead intake fields if not yet linked
        if (_partyWriteFacade != null &&
            !lead.VerifiedPartyId.HasValue &&
            !lead.OrganizationPartyId.HasValue &&
            !lead.PersonPartyId.HasValue)
        {
            var orgName = !string.IsNullOrWhiteSpace(lead.SubmissionCompanyName) ? lead.SubmissionCompanyName.Trim()
                        : !string.IsNullOrWhiteSpace(lead.CompanyName) ? lead.CompanyName.Trim() : null;

            var personName = !string.IsNullOrWhiteSpace(lead.SubmissionContactName) ? lead.SubmissionContactName.Trim()
                           : !string.IsNullOrWhiteSpace(lead.ContactName) ? lead.ContactName.Trim()
                           : !string.IsNullOrWhiteSpace(lead.FirstName) ? $"{lead.FirstName} {lead.LastName}".Trim() : null;

            Guid? autoOrgPartyId = null;
            Guid? autoPersonPartyId = null;

            if (!string.IsNullOrWhiteSpace(orgName))
            {
                var createdOrgId = await _partyWriteFacade.EnsureOrganizationPartyAsync(orgName, null, ct);
                if (createdOrgId != Guid.Empty)
                {
                    autoOrgPartyId = createdOrgId;
                }
            }

            if (!string.IsNullOrWhiteSpace(personName))
            {
                var createdPersonId = await _partyWriteFacade.EnsurePersonPartyAsync(personName, null, ct);
                if (createdPersonId != Guid.Empty)
                {
                    autoPersonPartyId = createdPersonId;
                }
            }

            var targetPartyForContacts = autoOrgPartyId ?? autoPersonPartyId;
            if (targetPartyForContacts.HasValue)
            {
                if (!string.IsNullOrWhiteSpace(lead.Email))
                {
                    await _partyWriteFacade.EnsureContactPointAsync(targetPartyForContacts.Value, "Email", lead.Email, true, ct);
                }
                if (!string.IsNullOrWhiteSpace(lead.Phone))
                {
                    await _partyWriteFacade.EnsureContactPointAsync(targetPartyForContacts.Value, "Phone", lead.Phone, false, ct);
                }
            }

            if (autoOrgPartyId.HasValue && autoPersonPartyId.HasValue)
            {
                await _partyWriteFacade.EnsureRelationshipAsync(autoPersonPartyId.Value, autoOrgPartyId.Value, "PrimaryContact", ct);
            }

            if (autoOrgPartyId.HasValue || autoPersonPartyId.HasValue)
            {
                lead.LinkParty(autoOrgPartyId, autoPersonPartyId, lead.AccountId);
            }
        }

        var effectivePartyId = lead.VerifiedPartyId ?? lead.OrganizationPartyId ?? lead.PersonPartyId;

        // PD-1 Non-Bypassable Party Gate:
        var proposalStage = pipeline.Stages.FirstOrDefault(s => s.StageKey == "default.proposal");
        if (proposalStage != null && stage.SortOrder >= proposalStage.SortOrder)
        {
            if (!effectivePartyId.HasValue)
            {
                return Error.Validation("CRM_OPPORTUNITY_PARTY_REQUIRED", "A verified canonical Party must be linked before advancing to Proposal, closing Won, or requesting fulfillment.");
            }
        }

        // Enforce configured RequiredExitFieldsJson on any prior stages traversed when converting directly past the initial stage
        var priorStages = pipeline.Stages
            .Where(s => s.SortOrder < stage.SortOrder && !string.IsNullOrWhiteSpace(s.RequiredExitFieldsJson))
            .OrderBy(s => s.SortOrder);

        foreach (var priorStage in priorStages)
        {
            try
            {
                var exitFields = JsonSerializer.Deserialize<List<string>>(priorStage.RequiredExitFieldsJson!);
                if (exitFields is { Count: > 0 })
                {
                    foreach (var field in exitFields)
                    {
                        if (string.Equals(field, "partyId", StringComparison.OrdinalIgnoreCase) && !effectivePartyId.HasValue)
                        {
                            return Error.Validation("CRM_OPPORTUNITY_PARTY_REQUIRED", $"A verified Account or Contact must be linked before exiting stage '{priorStage.LabelEn}'.");
                        }

                        if (string.Equals(field, "estimatedAmount", StringComparison.OrdinalIgnoreCase) && request.EstimatedAmount <= 0m)
                        {
                            return Error.Validation("CRM_STAGE_EXIT_FIELD_REQUIRED", $"Estimated Deal Amount is required before exiting stage '{priorStage.LabelEn}'.");
                        }

                        if (string.Equals(field, "targetCloseDate", StringComparison.OrdinalIgnoreCase) && !request.TargetCloseDate.HasValue)
                        {
                            return Error.Validation("CRM_STAGE_EXIT_FIELD_REQUIRED", $"Target Close Date is required before exiting stage '{priorStage.LabelEn}'.");
                        }

                        if (string.Equals(field, "primaryContactRole", StringComparison.OrdinalIgnoreCase))
                        {
                            return Error.Validation("CRM_STAGE_EXIT_FIELD_REQUIRED", $"Primary Contact Role is required before exiting stage '{priorStage.LabelEn}'.");
                        }

                        if (string.Equals(field, "solutionFitConfirmed", StringComparison.OrdinalIgnoreCase))
                        {
                            return Error.Validation("CRM_STAGE_EXIT_FIELD_REQUIRED", $"Solution Fit Confirmed is required before exiting stage '{priorStage.LabelEn}'.");
                        }
                    }
                }
            }
            catch (JsonException)
            {
                // Ignore malformed JSON in legacy stage rows
            }
        }

        // Resolve or create CrmAccountPartyRef if lead has OrganizationPartyId and no AccountId
        if (!lead.AccountId.HasValue && lead.OrganizationPartyId.HasValue)
        {
            var existingAccount = await _accountPartyRefRepository.GetByPartyIdAsync(lead.OrganizationPartyId.Value, ct);
            if (existingAccount != null)
            {
                lead.AccountId = existingAccount.Id;
            }
            else
            {
                var newAccount = new CrmAccountPartyRef
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId.Value,
                    PartyId = lead.OrganizationPartyId.Value,
                    PartyTypeSnapshot = PartyTypeSnapshot.Organization,
                    OwnerUserId = lead.OwnerUserId ?? callerUserId.Value,
                    OwnerTeamId = lead.OwnerTeamId
                };
                await _accountPartyRefRepository.AddAsync(newAccount, ct);
                lead.AccountId = newAccount.Id;
            }
        }

        // Resolve or create CrmContactPartyRef if lead has PersonPartyId and no ConvertedContactId
        if (!lead.ConvertedContactId.HasValue && lead.PersonPartyId.HasValue)
        {
            var existingContact = await _contactPartyRefRepository.GetByPersonPartyIdAsync(lead.PersonPartyId.Value, ct);
            if (existingContact != null)
            {
                lead.ConvertedContactId = existingContact.Id;
            }
            else
            {
                var newContact = new CrmContactPartyRef
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId.Value,
                    PersonPartyId = lead.PersonPartyId.Value,
                    PrimaryAccountId = lead.AccountId,
                    JobTitleSnapshot = null,
                    OwnerUserId = lead.OwnerUserId ?? callerUserId.Value,
                    OwnerTeamId = lead.OwnerTeamId
                };
                await _contactPartyRefRepository.AddAsync(newContact, ct);
                lead.ConvertedContactId = newContact.Id;
            }
        }

        var partyId = lead.VerifiedPartyId ?? lead.OrganizationPartyId ?? lead.PersonPartyId;
        var opportunityId = Guid.NewGuid();

        var opportunity = new CrmOpportunity
        {
            Id = opportunityId,
            TenantId = tenantId.Value,
            Title = request.OpportunityTitle.Trim(),
            LeadId = lead.Id,
            AccountId = lead.AccountId,
            PartyId = partyId,
            PipelineId = pipeline.Id,
            StageId = stage.Id,
            StageKey = stage.StageKey,
            StageLabelEnSnapshot = stage.LabelEn,
            StageLabelArSnapshot = stage.LabelAr,
            PipelineVersionSnapshot = 1,
            OwnerUserId = lead.OwnerUserId ?? callerUserId.Value,
            OwnerTeamId = lead.OwnerTeamId,
            DealKind = request.DealKind,
            EstimatedAmount = request.EstimatedAmount,
            CurrencyCode = request.CurrencyCode.Trim().ToUpperInvariant(),
            TargetCloseDate = request.TargetCloseDate,
            Status = OpportunityStatus.Open,
            DirectCreateRationale = request.DirectCreateRationale?.Trim(),
            RowVersion = Guid.NewGuid().ToByteArray()
        };

        var history = new CrmOpportunityStageHistory
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId.Value,
            OpportunityId = opportunityId,
            PipelineId = pipeline.Id,
            PipelineVersion = 1,
            FromStageKey = null,
            ToStageKey = stage.StageKey,
            FromStageLabelEnSnapshot = null,
            FromStageLabelArSnapshot = null,
            ToStageLabelEnSnapshot = stage.LabelEn,
            ToStageLabelArSnapshot = stage.LabelAr,
            FromStatus = OpportunityStatus.Open,
            ToStatus = OpportunityStatus.Open,
            TransitionKind = OpportunityStageTransitionKind.Created,
            UsedStageOverride = false,
            ActorUserId = callerUserId.Value,
            OccurredAtUtc = DateTime.UtcNow
        };

        if (partyId.HasValue)
        {
            var hasOppCorrelation = await _correlationRepository.ExistsAsync(
                "crm.opportunity",
                opportunity.Id,
                partyId.Value,
                "OpportunityPartyLink",
                ct);

            if (!hasOppCorrelation)
            {
                var oppCorrelation = new CrmPartyOperationCorrelation
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId.Value,
                    CrmEntityType = "crm.opportunity",
                    CrmEntityId = opportunity.Id,
                    PartyId = partyId.Value,
                    CorrelationKind = "OpportunityPartyLink",
                    CorrelatedAtUtc = DateTime.UtcNow
                };
                await _correlationRepository.AddAsync(oppCorrelation, ct);
            }
        }

        lead.Convert(opportunityId, lead.AccountId, lead.ConvertedContactId);

        await _opportunityRepository.AddAsync(opportunity, ct);
        _opportunityRepository.AddStageHistory(history);

        var restrictedFields = await _restrictedFieldsResolver.GetRestrictedFieldsAsync("crm.leads", ct);
        var resultLeadDto = CrmLeadDtoMapper.MapToDto(lead, restrictedFields, _idEncryption, isReplay: false);
        var resultOppDto = CrmOpportunityDtoMapper.MapToDto(opportunity, restrictedFields, _idEncryption, isReplay: false);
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
            ResponsePayloadJson = CRM.Application.Common.CrmIdempotencyHelper.SerializeSnapshot(responseDto),
            ExpiresAtUtc = DateTime.UtcNow.AddDays(30)
        };

        _idempotencyStore.AddReceipt(receipt);

        var (savedPrimary, winningReceipt, raceError) = await CRM.Application.Common.CrmIdempotencyHelper.SaveWithRaceRecoveryAsync(
            _unitOfWork,
            _idempotencyStore,
            tenantId.Value,
            "crm.leads.convert",
            idempotencyKeyHash,
            payloadHash,
            ct);

        if (!savedPrimary)
        {
            if (raceError is not null)
                return raceError;

            if (winningReceipt is not null)
                return await BuildReplayResponseAsync(winningReceipt, leadId, tenantId.Value, callerUserId.Value, ct);
        }

        return responseDto;
    }

    private async Task<Result<ConvertLeadResultDto>> BuildReplayResponseAsync(
        CrmIdempotencyReceipt existingReceipt,
        Guid leadId,
        Guid tenantId,
        Guid callerUserId,
        CancellationToken ct)
    {
        var cachedLead = await _leadRepository.GetByIdAsync(leadId, ct);
        if (cachedLead == null || cachedLead.IsDeleted || cachedLead.TenantId != tenantId || !cachedLead.ConvertedOpportunityId.HasValue)
        {
            return Error.NotFound("NotFound", "Lead was not found.");
        }

        var cachedOpportunity = await _opportunityRepository.GetByIdAsync(cachedLead.ConvertedOpportunityId.Value, ct);
        if (cachedOpportunity == null || cachedOpportunity.IsDeleted || cachedOpportunity.TenantId != tenantId)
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
            ct);

        if (!canViewCached)
        {
            return Error.NotFound("NotFound", "Lead was not found.");
        }

        await _idempotencyStore.UpdateReplayAsync(existingReceipt.Id, DateTime.UtcNow, ct);
        var replayRestricted = await _restrictedFieldsResolver.GetRestrictedFieldsAsync("crm.leads", ct);
        var leadDto = CrmLeadDtoMapper.MapToDto(cachedLead, replayRestricted, _idEncryption, isReplay: true);
        var oppDto = CrmOpportunityDtoMapper.MapToDto(cachedOpportunity, replayRestricted, _idEncryption, isReplay: true);
        return new ConvertLeadResultDto(leadDto, oppDto);
    }

    private static string ComputePayloadHash(ConvertLeadToOpportunityCommand request)
    {
        var canonical = new
        {
            request.LeadId,
            OpportunityTitle = request.OpportunityTitle.Trim(),
            request.EstimatedAmount,
            CurrencyCode = request.CurrencyCode.Trim().ToUpperInvariant(),
            TargetStageKey = request.TargetStageKey?.Trim(),
            request.TargetCloseDate,
            DealKind = request.DealKind.ToString(),
            DirectCreateRationale = request.DirectCreateRationale?.Trim()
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
