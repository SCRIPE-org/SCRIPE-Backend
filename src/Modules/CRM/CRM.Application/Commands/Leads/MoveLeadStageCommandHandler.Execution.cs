using Core.Application.Common;
using CRM.Application.DTOs.Workflows;
using CRM.Application.Mapping;
using CRM.Application.Services;
using CRM.Domain.Entities;
using CRM.Domain.Enums;

namespace CRM.Application.Commands.Leads;

/// <summary>
/// Dynamic inputs, workflow evaluation, and deal conversion execution delegates for <see cref="MoveLeadStageCommandHandler"/>.
/// </summary>
public sealed partial class MoveLeadStageCommandHandler
{
    private Task<Error?> ApplyDynamicInputsAndVerifyContactsAsync(
        CrmLead lead,
        MoveLeadStageCommand request,
        Guid tenantId,
        CancellationToken ct
    ) =>
        LeadStageDynamicInputApplier.ApplyDynamicInputsAndVerifyContactsAsync(
            lead,
            request,
            tenantId,
            _idEncryption,
            _accountContactRefRepository,
            _personContactRefRepository,
            _contactReadService,
            _tenantUserLookupReader,
            ct
        );

    private async Task<Result<WorkflowEvaluationResult?>> EvaluateLeadWorkflowTransitionAsync(
        CrmLead lead,
        CrmPipeline? pipeline,
        List<CrmPipelineStage> stages,
        string currentStageKey,
        CrmPipelineStage? targetStage,
        MoveLeadStageCommand request,
        string? userProvidedReason,
        CancellationToken ct
    )
    {
        if (
            pipeline is null
            || targetStage is null
            || !WorkflowPipelineMapper.HasConfiguredTransitions(pipeline)
        )
            return (WorkflowEvaluationResult?)null;

        var spec = WorkflowPipelineMapper.BuildSpec(pipeline, stages, out var referencedPerms);
        var grantedPerms = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var perm in referencedPerms)
        {
            if (_currentUser.IsSystemProtectedUser || _currentUser.HasPermission(perm))
                grantedPerms.Add(perm);
        }

        var hasVerifiedContact =
            lead.VerifiedContactId.HasValue
            || lead.OrganizationContactId.HasValue
            || lead.PersonContactId.HasValue
            || lead.AccountId.HasValue;

        var recordFields = BuildLeadRecordFields(lead, request.CustomFields);
        var tenantId = lead.TenantId ?? _currentUser.EffectiveTenantId ?? Guid.Empty;
        IReadOnlyList<CrmWorkflowRoleDefinition> configuredRoles =
            Array.Empty<CrmWorkflowRoleDefinition>();
        if (_settingsRepository is not null && tenantId != Guid.Empty)
        {
            var tenantSettings = await _settingsRepository.GetOrCreateTenantSettingsAsync(
                tenantId,
                ct
            );
            configuredRoles = CrmWorkflowPrincipalResolver.ParseConfiguredRoles(
                tenantSettings?.CustomFieldsConfigJson,
                _idEncryption
            );
        }

        var callerTeamIds = await CrmWorkflowTransitionGuard.ResolveCallerTeamIdsAsync(
            tenantId,
            _currentUser.Id,
            _teamMembershipReader,
            ct
        );
        var userRoles = CrmWorkflowPrincipalResolver.ResolveCallerWorkflowRoles(
            _currentUser,
            configuredRoles,
            _idEncryption,
            callerTeamIds
        );

        var isPipelineManager = await CrmWorkflowTransitionGuard.ResolveIsPipelineManagerAsync(
            _visibilityPolicy,
            tenantId,
            _currentUser.Id,
            pipeline.Id,
            CrmGrantEntityType.Lead,
            ct
        );

        var (ownerManagerUserId, teamLeadUserId) =
            await CrmWorkflowPrincipalResolver.ResolveOrgPrincipalsAsync(
                tenantId,
                lead.OwnerUserId,
                lead.OwnerTeamId,
                _staffReader,
                _teamMembershipReader,
                ct
            );

        var visitedStageKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            currentStageKey,
        };
        if (
            recordFields.TryGetValue("visitedStageKeys", out var rawVisited)
            && !string.IsNullOrWhiteSpace(rawVisited)
        )
        {
            foreach (
                var k in rawVisited.Split(
                    ',',
                    StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries
                )
            )
                visitedStageKeys.Add(k);
        }

        var allActivitiesCompleted = true;
        if (_activityRepository != null)
        {
            var leadActivities = await _activityRepository.GetActivitiesByParentAsync(
                lead.Id,
                null,
                null,
                ct
            );
            if (
                leadActivities is { Count: > 0 }
                && leadActivities.Any(a =>
                    !string.IsNullOrWhiteSpace(a.MetadataJson)
                    && (
                        a.MetadataJson.Contains(
                            "\"status\":\"Open\"",
                            StringComparison.OrdinalIgnoreCase
                        )
                        || a.MetadataJson.Contains(
                            "\"isCompleted\":false",
                            StringComparison.OrdinalIgnoreCase
                        )
                    )
                )
            )
            {
                allActivitiesCompleted = false;
            }
        }

        var (hasManagerApproval, approvedByRoles) =
            CrmWorkflowTransitionGuard.ResolveLeadApprovalTokens(
                _currentUser,
                lead,
                configuredRoles,
                userRoles,
                ownerManagerUserId,
                teamLeadUserId,
                isPipelineManager
            );

        var leadContactId = lead.VerifiedContactId ?? lead.OrganizationContactId ?? lead.PersonContactId;
        var hasActiveQuote =
            _catalogQuoteLookupReader is not null
            && await _catalogQuoteLookupReader.HasActiveQuoteAsync(
                tenantId,
                leadContactId,
                lead.Id,
                DateTime.UtcNow,
                ct
            );

        var evalContext = new WorkflowEvaluationContext(
            CurrentStageKey: currentStageKey,
            TargetStageKey: targetStage.StageKey,
            ActorUserId: _currentUser.Id,
            LastTransitionActorUserId: lead.ModifiedBy ?? lead.QualifiedByUserId,
            UserPermissions: grantedPerms,
            UserRoles: userRoles,
            VisitedStageKeys: visitedStageKeys,
            HasVerifiedContact: hasVerifiedContact,
            EstimatedAmount: lead.EstimatedValue,
            AllActivitiesCompleted: allActivitiesCompleted,
            HasManagerApproval: hasManagerApproval,
            HasActiveQuote: hasActiveQuote,
            IsSystemOrApiTrigger: _currentUser.IsSystemProtectedUser,
            Reason: userProvidedReason,
            AuditNote: request.AuditNote?.Trim() ?? userProvidedReason,
            RecordFields: recordFields,
            RecordOwnerUserId: lead.OwnerUserId,
            RecordCreatorUserId: lead.CreatedBy,
            OwnerManagerUserId: ownerManagerUserId,
            TeamLeadUserId: teamLeadUserId,
            ApprovedByRoles: approvedByRoles,
            ValidateInputProvided: true,
            TransitionId: request.TransitionId,
            IsPipelineManager: isPipelineManager
        );

        var evalResult = _workflowEngine.EvaluateTransition(spec, evalContext);
        if (!evalResult.IsAllowed)
        {
            var code = evalResult.ErrorCode ?? "CRM_WORKFLOW_TRANSITION_NOT_ALLOWED";
            var msg = evalResult.ErrorMessage ?? "Lead workflow transition is not allowed.";
            if (
                code
                is "CRM_WORKFLOW_TRANSITION_LOCKED"
                    or "CRM_STAGE_OVERRIDE_FORBIDDEN"
                    or "CRM_TRANSITION_API_ONLY"
                    or "CRM_SEPARATION_OF_DUTIES"
            )
                return Error.Forbidden(code, msg);
            return Error.Validation(code, msg);
        }

        return evalResult;
    }

    private Task ExecuteLeadPostActionsAsync(
        CrmLead lead,
        CrmPipeline? pipeline,
        string fromStageKey,
        CrmPipelineStage? targetStage,
        WorkflowEvaluationResult? evalResult,
        Guid tenantId,
        Guid callerUserId,
        List<Func<CancellationToken, Task>> postCommitActions,
        CancellationToken ct
    ) =>
        LeadWorkflowPostActionRunner.ExecuteLeadPostActionsAsync(
            lead,
            targetStage,
            evalResult,
            tenantId,
            callerUserId,
            _currentUser,
            _activityRepository,
            ct,
            _idEncryption,
            _settingsRepository,
            _staffReader,
            _teamMembershipReader,
            _tenantUserLookupReader,
            _notificationService,
            _followUpTaskService,
            postCommitActions,
            pipeline?.Key,
            fromStageKey
        );

    private Task<Error?> ExecuteAtomicDealConversionAsync(
        CrmLead lead,
        MoveLeadStageCommand request,
        Guid tenantId,
        CancellationToken ct
    ) =>
        LeadAtomicDealConversionExecutor.ExecuteAtomicDealConversionAsync(
            lead,
            request,
            tenantId,
            _currentUser.Id ?? Guid.Empty,
            _idEncryption,
            _opportunityRepository,
            _pipelineRepository,
            _contactWriteFacade,
            _accountContactRefRepository,
            _personContactRefRepository,
            ct
        );
}
