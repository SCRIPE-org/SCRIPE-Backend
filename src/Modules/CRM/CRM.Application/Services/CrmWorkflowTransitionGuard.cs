using Core.Application.Abstractions;
using Core.Application.Abstractions.Crm;
using Core.Application.Common;
using CRM.Application.Abstractions;
using CRM.Application.DTOs.Workflows;
using CRM.Application.Mapping;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;

namespace CRM.Application.Services;

/// <summary>
/// Shared server-authoritative guard that evaluates <see cref="IWorkflowEngine"/> transition rules,
/// configured <c>crmRoles</c>, HRMS/OrganizationCore principals, pipeline ACL manager status,
/// persisted <see cref="CrmApprovalDecision"/> records, and live CPQ quote verification across all
/// CRM lifecycle transition and mutation handlers.
/// </summary>
public static partial class CrmWorkflowTransitionGuard
{
    public static async Task<Result<WorkflowEvaluationResult?>> EvaluateOpportunityTransitionAsync(
        IWorkflowEngine workflowEngine,
        CrmOpportunity opportunity,
        CrmPipeline pipeline,
        string fromStageKey,
        string targetStageKey,
        string? reason,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        ICrmRecordVisibilityPolicy? visibilityPolicy,
        ICrmSalesActivityRepository? activityRepository,
        CrmStageGovernanceDependencies? deps,
        CancellationToken ct
    )
    {
        if (!WorkflowPipelineMapper.HasConfiguredTransitions(pipeline))
        {
            return Result.Success<WorkflowEvaluationResult?>(null);
        }

        var stages = pipeline.Stages.OrderBy(s => s.SortOrder).ToList();
        var spec = WorkflowPipelineMapper.BuildSpec(pipeline, stages, out var referencedPerms);
        var grantedPerms = CollectGrantedPermissions(currentUser, referencedPerms);
        var tenantId = opportunity.TenantId ?? currentUser.EffectiveTenantId ?? Guid.Empty;

        var configuredRoles = await LoadConfiguredRolesAsync(
            tenantId,
            deps?.SettingsRepository,
            idEncryption,
            ct
        );
        var callerTeamIds = await ResolveCallerTeamIdsAsync(
            tenantId,
            currentUser.Id,
            deps?.TeamMembershipReader,
            ct
        );
        var userRoles = CrmWorkflowPrincipalResolver.ResolveCallerWorkflowRoles(
            currentUser,
            configuredRoles,
            idEncryption,
            callerTeamIds
        );

        var isPipelineManager = await ResolveIsPipelineManagerAsync(
            visibilityPolicy,
            tenantId,
            currentUser.Id,
            pipeline.Id,
            CrmGrantEntityType.Opportunity,
            ct
        );

        var (ownerManagerUserId, teamLeadUserId) =
            await CrmWorkflowPrincipalResolver.ResolveOrgPrincipalsAsync(
                tenantId,
                opportunity.OwnerUserId,
                opportunity.OwnerTeamId,
                deps?.StaffReader,
                deps?.TeamMembershipReader,
                ct
            );

        bool hasOverrideAuthority =
            currentUser.IsSystemProtectedUser
            || currentUser.HasPermission("crm.opportunities.stage.override");

        var (hasPersistedApproval, persistedApprovedRoles) =
            await CrmWorkflowPrincipalResolver.ResolveValidPersistedApprovalsAsync(
                deps?.ApprovalDecisionRepository,
                tenantId,
                opportunity,
                fromStageKey,
                targetStageKey,
                ct,
                configuredRoles
            );

        var approvedByRoles = new HashSet<string>(
            persistedApprovedRoles,
            StringComparer.OrdinalIgnoreCase
        );
        if (hasOverrideAuthority)
        {
            foreach (var r in userRoles)
            {
                approvedByRoles.Add(r);
            }
        }

        var allActivitiesCompleted = await AreOpportunityActivitiesCompletedAsync(
            opportunity.Id,
            activityRepository,
            deps?.FollowUpTaskService,
            ct
        );

        var hasActiveQuote =
            deps?.CatalogQuoteLookupReader is not null
            && await deps.CatalogQuoteLookupReader.HasActiveQuoteAsync(
                tenantId,
                opportunity.CanonicalContactId,
                opportunity.Id,
                DateTime.UtcNow,
                ct
            );

        var evalContext = new WorkflowEvaluationContext(
            CurrentStageKey: fromStageKey,
            TargetStageKey: targetStageKey,
            ActorUserId: currentUser.Id,
            LastTransitionActorUserId: opportunity.ModifiedBy,
            IsSystemOrApiTrigger: currentUser.IsSystemProtectedUser,
            HasManagerApproval: hasOverrideAuthority || hasPersistedApproval,
            AllActivitiesCompleted: allActivitiesCompleted,
            HasVerifiedContact: opportunity.CanonicalContactId.HasValue,
            HasActiveQuote: hasActiveQuote,
            EstimatedAmount: opportunity.EstimatedAmount,
            TargetCloseDate: opportunity.TargetCloseDate,
            Reason: reason,
            AuditNote: reason,
            ValidateInputProvided: true,
            UserPermissions: grantedPerms,
            UserRoles: userRoles,
            VisitedStageKeys: [fromStageKey],
            RecordOwnerUserId: opportunity.OwnerUserId,
            RecordCreatorUserId: opportunity.CreatedBy,
            OwnerManagerUserId: ownerManagerUserId,
            TeamLeadUserId: teamLeadUserId,
            ApprovedByRoles: approvedByRoles,
            IsPipelineManager: isPipelineManager
        );

        var result = workflowEngine.EvaluateTransition(spec, evalContext);
        if (!result.IsAllowed)
        {
            return MapBlockedError(
                result,
                "CRM_WORKFLOW_TRANSITION_NOT_ALLOWED",
                "Opportunity workflow transition is not allowed."
            );
        }

        return Result.Success<WorkflowEvaluationResult?>(result);
    }

    public static async Task<Result<WorkflowEvaluationResult?>> EvaluateLeadTransitionAsync(
        IWorkflowEngine workflowEngine,
        CrmLead lead,
        CrmPipeline? pipeline,
        string fromStageKey,
        string targetStageKey,
        string? reason,
        string? auditNote,
        string? transitionId,
        IReadOnlyDictionary<string, string?>? recordFields,
        IReadOnlyCollection<string> visitedStageKeys,
        bool allActivitiesCompleted,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        ICrmRecordVisibilityPolicy? visibilityPolicy,
        CrmStageGovernanceDependencies? deps,
        CancellationToken ct
    )
    {
        if (pipeline is null || !WorkflowPipelineMapper.HasConfiguredTransitions(pipeline))
        {
            return Result.Success<WorkflowEvaluationResult?>(null);
        }

        var stages = pipeline.Stages.OrderBy(s => s.SortOrder).ToList();
        var spec = WorkflowPipelineMapper.BuildSpec(pipeline, stages, out var referencedPerms);
        var grantedPerms = CollectGrantedPermissions(currentUser, referencedPerms);
        var tenantId = lead.TenantId ?? currentUser.EffectiveTenantId ?? Guid.Empty;

        var configuredRoles = await LoadConfiguredRolesAsync(
            tenantId,
            deps?.SettingsRepository,
            idEncryption,
            ct
        );
        var callerTeamIds = await ResolveCallerTeamIdsAsync(
            tenantId,
            currentUser.Id,
            deps?.TeamMembershipReader,
            ct
        );
        var userRoles = CrmWorkflowPrincipalResolver.ResolveCallerWorkflowRoles(
            currentUser,
            configuredRoles,
            idEncryption,
            callerTeamIds
        );

        var isPipelineManager = await ResolveIsPipelineManagerAsync(
            visibilityPolicy,
            tenantId,
            currentUser.Id,
            pipeline.Id,
            CrmGrantEntityType.Lead,
            ct
        );

        var (ownerManagerUserId, teamLeadUserId) =
            await CrmWorkflowPrincipalResolver.ResolveOrgPrincipalsAsync(
                tenantId,
                lead.OwnerUserId,
                lead.OwnerTeamId,
                deps?.StaffReader,
                deps?.TeamMembershipReader,
                ct
            );

        var (hasManagerApproval, approvedByRoles) = ResolveLeadApprovalTokens(
            currentUser,
            lead,
            configuredRoles,
            userRoles,
            ownerManagerUserId,
            teamLeadUserId,
            isPipelineManager
        );

        var hasVerifiedContact =
            lead.VerifiedContactId.HasValue
            || lead.OrganizationContactId.HasValue
            || lead.PersonContactId.HasValue
            || lead.AccountId.HasValue;

        var canonicalContactIdForQuote = lead.VerifiedContactId
            ?? lead.OrganizationContactId
            ?? lead.PersonContactId;
        var hasActiveQuote =
            deps?.CatalogQuoteLookupReader is not null
            && await deps.CatalogQuoteLookupReader.HasActiveQuoteAsync(
                tenantId,
                canonicalContactIdForQuote,
                lead.Id,
                DateTime.UtcNow,
                ct
            );

        var evalContext = new WorkflowEvaluationContext(
            CurrentStageKey: fromStageKey,
            TargetStageKey: targetStageKey,
            ActorUserId: currentUser.Id,
            LastTransitionActorUserId: lead.ModifiedBy ?? lead.QualifiedByUserId,
            IsSystemOrApiTrigger: currentUser.IsSystemProtectedUser,
            HasManagerApproval: hasManagerApproval,
            AllActivitiesCompleted: allActivitiesCompleted,
            HasVerifiedContact: hasVerifiedContact,
            HasActiveQuote: hasActiveQuote,
            EstimatedAmount: lead.EstimatedValue,
            Reason: reason,
            AuditNote: auditNote ?? reason,
            ValidateInputProvided: true,
            UserPermissions: grantedPerms,
            UserRoles: userRoles,
            VisitedStageKeys: visitedStageKeys,
            RecordFields: recordFields,
            RecordOwnerUserId: lead.OwnerUserId,
            RecordCreatorUserId: lead.CreatedBy,
            OwnerManagerUserId: ownerManagerUserId,
            TeamLeadUserId: teamLeadUserId,
            ApprovedByRoles: approvedByRoles,
            TransitionId: transitionId,
            IsPipelineManager: isPipelineManager
        );

        var result = workflowEngine.EvaluateTransition(spec, evalContext);
        if (!result.IsAllowed)
        {
            return MapBlockedError(
                result,
                "CRM_WORKFLOW_TRANSITION_NOT_ALLOWED",
                "Lead workflow transition is not allowed."
            );
        }

        return Result.Success<WorkflowEvaluationResult?>(result);
    }
}
