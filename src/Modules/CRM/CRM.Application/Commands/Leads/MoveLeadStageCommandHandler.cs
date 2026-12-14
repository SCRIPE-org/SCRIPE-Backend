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
    private readonly ICrmSettingsRepository? _settingsRepository;
    private readonly IStaffReader? _staffReader;
    private readonly ITeamMembershipReader? _teamMembershipReader;
    private readonly INotificationService? _notificationService;
    private readonly ICatalogQuoteLookupReader? _catalogQuoteLookupReader;
    private readonly ICrmFollowUpTaskService? _followUpTaskService;
    private readonly IQuotaCounterService? _quotaCounterService;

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
        ICrmSalesActivityRepository? activityRepository = null,
        CrmStageGovernanceDependencies? governanceDependencies = null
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
        _partyWriteFacade = governanceDependencies?.PartyWriteFacade;
        _activityRepository = activityRepository;
        _settingsRepository = governanceDependencies?.SettingsRepository;
        _staffReader = governanceDependencies?.StaffReader;
        _teamMembershipReader = governanceDependencies?.TeamMembershipReader;
        _notificationService = governanceDependencies?.NotificationService;
        _catalogQuoteLookupReader = governanceDependencies?.CatalogQuoteLookupReader;
        _followUpTaskService = governanceDependencies?.FollowUpTaskService;
        _quotaCounterService = governanceDependencies?.QuotaCounterService;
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
            var canStage = await _visibilityPolicy.CanPerformActionOnRecordAsync(
                lead,
                tenantId.Value,
                _currentUser.Id.Value,
                Array.Empty<Guid>(),
                DateTime.UtcNow,
                ["crm.leads.update", "crm.leads.qualify"],
                CrmGrantEntityType.Lead,
                ct
            );
            if (!canStage)
            {
                return Error.NotFound("NotFound", "Lead was not found.");
            }
        }

        var flsErr = await CrmWriteFlsGuard.EnsureAllowedAsync(
            _restrictedFieldsResolver,
            _currentUser,
            request,
            ct
        );
        if (flsErr is not null)
        {
            return flsErr;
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

        var inputError = await ApplyDynamicInputsAndVerifyPartiesAsync(
            lead,
            request,
            tenantId.Value,
            ct
        );
        if (inputError != null)
        {
            return inputError;
        }

        var (pipeline, stages, currentStageKey, currentStage, targetStage) =
            await ResolveLeadPipelineStagesAsync(lead, request.TargetStageKey, ct);

        if (targetStage is null && stages.Count > 0)
        {
            return Error.Validation(
                "CRM_WORKFLOW_TARGET_NOT_FOUND",
                $"Target stage '{request.TargetStageKey}' does not exist in active Lead workflow."
            );
        }

        // Validate exit gates on currentStage when advancing forward to a non-lost stage
        var isTargetLost =
            targetStage != null
            && string.Equals(
                targetStage.StatusCategory,
                "lost",
                StringComparison.OrdinalIgnoreCase
            );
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
            : (!string.IsNullOrWhiteSpace(request.AuditNote) ? request.AuditNote.Trim() : null);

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
        var wasCountedBeforeConversion = lead.Status != LeadStatus.Converted;

        if (
            triggersDealConversion
            && !lead.ConvertedOpportunityId.HasValue
            && _opportunityRepository != null
        )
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

            if (
                await CrmWriteFlsGuard.EnsureSuppliedFieldsAllowedAsync(
                    _restrictedFieldsResolver,
                    _currentUser,
                    "crm.opportunities",
                    ct,
                    ("estimatedAmount", request.EstimatedValue.HasValue),
                    ("title", request.ConvertDealTitle is not null),
                    ("currencyCode", request.Currency is not null)
                ) is
                { } oppFlsError
            )
                return oppFlsError;

            var dealError = await ExecuteAtomicDealConversionAsync(
                lead,
                request,
                tenantId.Value,
                ct
            );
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

        var postCommitActions = new List<Func<CancellationToken, Task>>();
        await ExecuteLeadPostActionsAsync(
            lead,
            pipeline,
            currentStageKey,
            targetStage,
            workflowEvaluation,
            tenantId.Value,
            _currentUser.Id ?? Guid.Empty,
            postCommitActions,
            ct
        );

        lead.ModifiedBy = _currentUser.Id;
        lead.ModifiedAt = DateTime.UtcNow;

        await _unitOfWork.SaveChangesAsync(ct);

        if (_quotaCounterService is not null)
        {
            if (wasCountedBeforeConversion && lead.Status == LeadStatus.Converted)
            {
                await _quotaCounterService.DecrementUsedAsync(
                    tenantId.Value,
                    QuotaResourceTypes.CrmLead,
                    ct
                );
            }
            else if (!wasCountedBeforeConversion && lead.Status != LeadStatus.Converted)
            {
                await _quotaCounterService.IncrementUsedAsync(
                    tenantId.Value,
                    QuotaResourceTypes.CrmLead,
                    ct
                );
            }
        }

        foreach (var postAction in postCommitActions)
        {
            await postAction(ct);
        }

        return await MapUpdatedLeadDtoAsync(lead, tenantId.Value, triggersDealConversion, ct);
    }
}
