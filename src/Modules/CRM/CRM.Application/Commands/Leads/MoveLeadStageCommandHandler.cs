using System.Text.Json;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Crm;
using Core.Application.Common;
using Core.Application.Idempotency;
using CRM.Application.Abstractions;
using CRM.Application.Authorization;
using CRM.Application.Commands.Opportunities;
using CRM.Application.Common;
using CRM.Application.DTOs.Leads;
using CRM.Application.DTOs.Workflows;
using CRM.Application.Mapping;
using CRM.Application.Services;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;
using FluentValidation;

namespace CRM.Application.Commands.Leads;

/// <summary>
/// Handler for <see cref="MoveLeadStageCommand"/> powered by <see cref="IWorkflowEngine"/> and <see cref="CrmLead.MoveWorkflowStage"/>.
/// </summary>
public sealed partial class MoveLeadStageCommandHandler
    : IRequestHandler<MoveLeadStageCommand, Result<CrmLeadDto>>
{
    private readonly ICrmLeadRepository _leadRepository;
    private readonly ICrmOpportunityRepository? _opportunityRepository;
    private readonly ICrmPipelineRepository _pipelineRepository;
    private readonly ICRMUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver;
    private readonly IWorkflowEngine _workflowEngine;
    private readonly ICrmAccountPartyRefRepository? _accountPartyRefRepository;
    private readonly ICrmPartyReadService? _partyReadService;
    private readonly ICrmRecordVisibilityPolicy? _visibilityPolicy;
    private readonly ICrmContactPartyRefRepository? _contactPartyRefRepository;
    private readonly Core.Application.Abstractions.Crm.ICrmTenantUserLookupReader? _tenantUserLookupReader;
    private readonly Core.Application.Abstractions.Crm.ICrmPartyWriteFacade? _partyWriteFacade;
    private readonly ICrmSalesActivityRepository? _activityRepository;

    public MoveLeadStageCommandHandler(
        ICrmLeadRepository leadRepository,
        ICrmPipelineRepository pipelineRepository,
        ICRMUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        IRestrictedFieldsResolver restrictedFieldsResolver,
        IWorkflowEngine? workflowEngine = null,
        ICrmOpportunityRepository? opportunityRepository = null,
        ICrmAccountPartyRefRepository? accountPartyRefRepository = null,
        ICrmPartyReadService? partyReadService = null,
        ICrmRecordVisibilityPolicy? visibilityPolicy = null,
        ICrmContactPartyRefRepository? contactPartyRefRepository = null,
        Core.Application.Abstractions.Crm.ICrmTenantUserLookupReader? tenantUserLookupReader = null,
        Core.Application.Abstractions.Crm.ICrmPartyWriteFacade? partyWriteFacade = null,
        ICrmSalesActivityRepository? activityRepository = null
    )
    {
        _leadRepository = leadRepository;
        _pipelineRepository = pipelineRepository;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _restrictedFieldsResolver = restrictedFieldsResolver;
        _workflowEngine = workflowEngine ?? new UniversalWorkflowEngine();
        _opportunityRepository = opportunityRepository;
        _accountPartyRefRepository = accountPartyRefRepository;
        _partyReadService = partyReadService;
        _visibilityPolicy = visibilityPolicy;
        _contactPartyRefRepository = contactPartyRefRepository;
        _tenantUserLookupReader = tenantUserLookupReader;
        _partyWriteFacade = partyWriteFacade;
        _activityRepository = activityRepository;
    }

    public async Task<Result<CrmLeadDto>> Handle(MoveLeadStageCommand request, CancellationToken ct)
    {
        var tenantId = _currentUser.EffectiveTenantId;
        if (!tenantId.HasValue || tenantId.Value == Guid.Empty)
            return Error.Forbidden(
                "CRM_TENANT_CONTEXT_REQUIRED",
                "A valid tenant context is required."
            );

        if (
            !_currentUser.IsSystemProtectedAdmin
            && !_currentUser.HasPermission("crm.leads.update")
            && !_currentUser.HasPermission("crm.leads.qualify")
            && !_currentUser.HasPermission("crm.leads.convert")
        )
        {
            return Error.Forbidden(
                "CRM_FORBIDDEN",
                "Missing required permission to move lead stages."
            );
        }

        var decryptedLead = CRM.Application.Common.CrmReferenceValidationHelper.DecryptRequiredId(
            _idEncryption,
            request.LeadId,
            "CRM_INVALID_LEAD_ID",
            "The specified lead ID is invalid."
        );
        if (decryptedLead.IsFailure)
        {
            return decryptedLead.Error;
        }
        var leadGuid = decryptedLead.Value;

        var lead = await _leadRepository.GetByIdAsync(leadGuid, ct);
        if (lead is null || lead.IsDeleted || lead.TenantId != tenantId.Value)
        {
            return Error.NotFound("NotFound", "Lead was not found.");
        }

        if (_visibilityPolicy is not null && _currentUser.Id.HasValue)
        {
            var canView = await _visibilityPolicy.CanViewRecordAsync(
                lead,
                tenantId.Value,
                _currentUser.Id.Value,
                Array.Empty<Guid>(),
                DateTime.UtcNow,
                CrmGrantEntityType.Lead,
                ct
            );
            if (!canView)
            {
                return Error.NotFound("NotFound", "Lead was not found.");
            }
        }

        if (!string.IsNullOrWhiteSpace(request.ExpectedRowVersion))
        {
            var expectedVersion = request.ExpectedRowVersion.Trim();
            var currentVersion =
                lead.RowVersion != null ? Convert.ToBase64String(lead.RowVersion) : string.Empty;
            if (!string.Equals(expectedVersion, currentVersion, StringComparison.Ordinal))
            {
                return Error.Conflict(
                    "CRM_CONCURRENCY_CONFLICT",
                    "The lead was modified by another operation."
                );
            }
        }

        var inputError = await ApplyDynamicInputsAndVerifyPartiesAsync(lead, request, tenantId.Value, ct);
        if (inputError != null)
        {
            return inputError;
        }

        var pipeline = lead.PipelineId.HasValue
            ? await _pipelineRepository.GetByIdWithStagesAsync(lead.PipelineId.Value, ct)
            : null;
        pipeline ??= await _pipelineRepository.GetActivePipelineAsync("lead", ct);
        var stages =
            pipeline?.Stages.OrderBy(s => s.SortOrder).ToList() ?? new List<CrmPipelineStage>();

        var currentStageKey = !string.IsNullOrWhiteSpace(lead.StageKey)
            ? lead.StageKey
            : MapStatusToStageKey(lead.Status);

        var currentStage = stages.FirstOrDefault(s =>
            string.Equals(s.StageKey, currentStageKey, StringComparison.OrdinalIgnoreCase)
        );

        var targetStageKey = request.TargetStageKey.Trim();
        var targetStage = stages.FirstOrDefault(s =>
            string.Equals(s.StageKey, targetStageKey, StringComparison.OrdinalIgnoreCase)
        );

        if (targetStage is null && stages.Count > 0)
        {
            if (string.Equals(targetStageKey, "lead.disqualified", StringComparison.OrdinalIgnoreCase)
                || string.Equals(targetStageKey, "disqualified", StringComparison.OrdinalIgnoreCase))
            {
                targetStage = stages.FirstOrDefault(s =>
                    string.Equals(s.StatusCategory, "lost", StringComparison.OrdinalIgnoreCase)
                    || s.StageKey.EndsWith(".disqualified", StringComparison.OrdinalIgnoreCase)
                );
            }
            else if (string.Equals(targetStageKey, "lead.converted", StringComparison.OrdinalIgnoreCase)
                     || string.Equals(targetStageKey, "converted", StringComparison.OrdinalIgnoreCase))
            {
                targetStage = stages.FirstOrDefault(s =>
                    string.Equals(s.StatusCategory, "done", StringComparison.OrdinalIgnoreCase)
                    || s.StageKey.EndsWith(".converted", StringComparison.OrdinalIgnoreCase)
                );
            }
        }

        if (targetStage is null && stages.Count > 0)
        {
            return Error.Validation(
                "CRM_WORKFLOW_TARGET_NOT_FOUND",
                $"Target stage '{request.TargetStageKey}' does not exist in active Lead workflow."
            );
        }

        // Validate exit gates on currentStage when advancing forward to a non-lost stage
        var isTargetLost = targetStage != null && string.Equals(targetStage.StatusCategory, "lost", StringComparison.OrdinalIgnoreCase);
        if (
            currentStage is not null
            && targetStage is not null
            && !isTargetLost
            && targetStage.SortOrder > currentStage.SortOrder
        )
        {
            var exitErr = ValidateLeadExitGates(
                lead,
                currentStage,
                request.CustomFields,
                request.NextStepSummary
            );
            if (exitErr is not null)
            {
                return exitErr;
            }
        }

        var userProvidedReason = !string.IsNullOrWhiteSpace(request.Reason)
            ? request.Reason.Trim()
            : (!string.IsNullOrWhiteSpace(request.AuditNote)
                ? request.AuditNote.Trim()
                : null);

        var evalResult = await EvaluateLeadWorkflowTransitionAsync(
            lead,
            pipeline,
            stages,
            currentStageKey,
            targetStage,
            request,
            userProvidedReason,
            ct
        );
        if (!evalResult.IsSuccess)
        {
            return evalResult.Error;
        }

        var workflowEvaluation = evalResult.Value;
        var triggersDealConversion =
            (workflowEvaluation?.TriggersDealConversion ?? false)
            || (targetStage?.TriggerDealConversion ?? false);

        if (triggersDealConversion && !lead.ConvertedOpportunityId.HasValue && _opportunityRepository != null)
        {
            if (
                !_currentUser.IsSystemProtectedAdmin
                && !_currentUser.HasPermission("crm.opportunities.create")
                && !_currentUser.HasPermission("crm.leads.qualify")
            )
            {
                return Error.Forbidden(
                    "CRM_DEAL_CONVERSION_FORBIDDEN",
                    "You do not have permission to convert leads into deals."
                );
            }

            var dealError = await ExecuteAtomicDealConversionAsync(lead, request, tenantId.Value, ct);
            if (dealError != null)
            {
                return dealError;
            }
        }

        lead.MoveWorkflowStage(
            stageKey: targetStage?.StageKey ?? request.TargetStageKey.Trim(),
            statusCategory: targetStage?.StatusCategory ?? "in_progress",
            labelEn: targetStage?.LabelEn ?? request.TargetStageKey.Trim(),
            labelAr: targetStage?.LabelAr,
            pipelineId: pipeline?.Id,
            stageId: targetStage?.Id,
            triggersDealConversion: triggersDealConversion
        );

        await ExecuteLeadPostActionsAsync(
            lead,
            targetStage,
            workflowEvaluation,
            tenantId.Value,
            _currentUser.Id ?? Guid.Empty,
            ct
        );

        lead.ModifiedBy = _currentUser.Id;
        lead.ModifiedAt = DateTime.UtcNow;

        await _unitOfWork.SaveChangesAsync(ct);

        var restrictedFields = await _restrictedFieldsResolver.GetRestrictedFieldsAsync(
            "crm.leads",
            ct
        );
        var displayNames = await CRM.Application.Common.CrmDisplayNameResolutionHelper.ResolveForLeadsAsync(
            tenantId.Value,
            [lead],
            _partyReadService,
            _accountPartyRefRepository,
            _tenantUserLookupReader,
            null,
            ct
        );
        var dto = CrmLeadDtoMapper.MapToDto(
            lead,
            restrictedFields,
            _idEncryption,
            isReplay: false,
            displayNames.GetValueOrDefault(lead.Id)
        );
        return dto with
        {
            TriggerDealConversion = triggersDealConversion,
            ConvertedOpportunityId = lead.ConvertedOpportunityId.HasValue
                ? _idEncryption.Encrypt(lead.ConvertedOpportunityId.Value)
                : null
        };
    }
}
