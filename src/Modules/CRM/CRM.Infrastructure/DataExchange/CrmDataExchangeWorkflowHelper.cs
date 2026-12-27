using Core.Application.Abstractions;
using Core.Application.DataExchange;
using CRM.Application.DTOs.Workflows;
using CRM.Application.Mapping;
using CRM.Application.Services;
using CRM.Domain.Entities;
using CRM.Domain.Enums;

namespace CRM.Infrastructure.DataExchange;

/// <summary>
/// Evaluates <see cref="UniversalWorkflowEngine"/> transition rules during DataExchange bulk imports
/// so CSV/Excel upserts cannot silently bypass configured stage gates or approval locks.
/// </summary>
public static class CrmDataExchangeWorkflowHelper
{
    private static readonly UniversalWorkflowEngine Engine = new();

    public static DataExchangeRowOutcome? EvaluateOpportunityImportStageTransition(
        DataExchangeRowPayload row,
        DataExchangeExecutionContext context,
        CrmOpportunity existing,
        CrmPipeline oppPipeline,
        CrmPipelineStage targetStage,
        Guid? effectiveContactId,
        decimal? parsedAmount,
        DateTime? parsedCloseDate,
        ICurrentUser? currentUser
    )
    {
        if (!WorkflowPipelineMapper.HasConfiguredTransitions(oppPipeline))
        {
            return null;
        }

        var stages = oppPipeline.Stages.OrderBy(s => s.SortOrder).ToList();
        var spec = WorkflowPipelineMapper.BuildSpec(oppPipeline, stages, out var referencedPerms);
        var grantedPerms = CollectPermissions(currentUser, referencedPerms);
        var userRoles = currentUser?.Roles is not null
            ? new HashSet<string>(currentUser.Roles, StringComparer.OrdinalIgnoreCase)
            : new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        var hasOverride =
            currentUser is not null
            && (
                currentUser.IsSystemProtectedUser
                || currentUser.HasPermission("crm.opportunities.stage.override")
            );

        var evalCtx = new WorkflowEvaluationContext(
            CurrentStageKey: existing.StageKey,
            TargetStageKey: targetStage.StageKey,
            ActorUserId: currentUser?.Id ?? context.ActorUserId,
            LastTransitionActorUserId: existing.ModifiedBy,
            IsSystemOrApiTrigger: false,
            HasManagerApproval: hasOverride,
            AllActivitiesCompleted: true,
            HasVerifiedContact: effectiveContactId.HasValue,
            HasActiveQuote: false,
            EstimatedAmount: parsedAmount ?? existing.EstimatedAmount,
            TargetCloseDate: parsedCloseDate ?? existing.TargetCloseDate,
            Reason: "Updated via Data Exchange Studio",
            AuditNote: "Updated via Data Exchange Studio",
            ValidateInputProvided: true,
            UserPermissions: grantedPerms,
            UserRoles: userRoles,
            VisitedStageKeys: [existing.StageKey],
            RecordOwnerUserId: existing.OwnerUserId,
            RecordCreatorUserId: existing.CreatedBy,
            ApprovedByRoles: hasOverride ? userRoles : null
        );

        var result = Engine.EvaluateTransition(spec, evalCtx);
        if (result.IsAllowed)
        {
            return null;
        }

        return new DataExchangeRowOutcome(
            row.RowNumber,
            false,
            null,
            false,
            row.ExternalKey,
            result.ErrorCode ?? "CRM_WORKFLOW_TRANSITION_NOT_ALLOWED",
            "StageKey",
            result.ErrorMessage
                ?? "Workflow transition rules block this stage update during bulk import."
        );
    }

    public static DataExchangeRowOutcome? EvaluateLeadImportStatusTransition(
        DataExchangeRowPayload row,
        DataExchangeExecutionContext context,
        CrmLead existing,
        CrmPipeline? leadPipeline,
        LeadStatus? parsedStatus,
        QualificationDecision? parsedDecision,
        decimal? parsedEstimatedValue,
        ICurrentUser? currentUser
    )
    {
        if (leadPipeline is null || !WorkflowPipelineMapper.HasConfiguredTransitions(leadPipeline))
        {
            return null;
        }

        var desiredStatus = ResolveDesiredLeadStatus(existing, parsedStatus, parsedDecision);
        if (!desiredStatus.HasValue || desiredStatus.Value == existing.Status)
        {
            return null;
        }

        var fromKey = existing.StageKey ?? MapLeadStatusToStageKey(existing.Status);
        var toKey = MapLeadStatusToStageKey(desiredStatus.Value);
        if (string.Equals(fromKey, toKey, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var stages = leadPipeline.Stages.OrderBy(s => s.SortOrder).ToList();
        var spec = WorkflowPipelineMapper.BuildSpec(leadPipeline, stages, out var referencedPerms);
        var grantedPerms = CollectPermissions(currentUser, referencedPerms);
        var userRoles = currentUser?.Roles is not null
            ? new HashSet<string>(currentUser.Roles, StringComparer.OrdinalIgnoreCase)
            : new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var hasOverride =
            currentUser is not null
            && (
                currentUser.IsSystemProtectedUser
                || currentUser.HasPermission("crm.opportunities.stage.override")
            );
        var hasVerifiedContact =
            existing.VerifiedContactId.HasValue
            || existing.OrganizationContactId.HasValue
            || existing.PersonContactId.HasValue
            || existing.AccountId.HasValue;

        var evalCtx = new WorkflowEvaluationContext(
            CurrentStageKey: fromKey,
            TargetStageKey: toKey,
            ActorUserId: currentUser?.Id ?? context.ActorUserId,
            LastTransitionActorUserId: existing.ModifiedBy ?? existing.QualifiedByUserId,
            IsSystemOrApiTrigger: false,
            HasManagerApproval: hasOverride,
            AllActivitiesCompleted: true,
            HasVerifiedContact: hasVerifiedContact,
            EstimatedAmount: parsedEstimatedValue ?? existing.EstimatedValue,
            ValidateInputProvided: true,
            UserPermissions: grantedPerms,
            UserRoles: userRoles,
            VisitedStageKeys: [fromKey],
            RecordOwnerUserId: existing.OwnerUserId,
            RecordCreatorUserId: existing.CreatedBy,
            ApprovedByRoles: hasOverride ? userRoles : null
        );

        var result = Engine.EvaluateTransition(spec, evalCtx);
        if (result.IsAllowed)
        {
            return null;
        }

        return new DataExchangeRowOutcome(
            row.RowNumber,
            false,
            null,
            false,
            row.ExternalKey,
            result.ErrorCode ?? "CRM_WORKFLOW_TRANSITION_NOT_ALLOWED",
            "Status",
            result.ErrorMessage
                ?? "Workflow transition rules block this lead status update during bulk import."
        );
    }

    private static LeadStatus? ResolveDesiredLeadStatus(
        CrmLead existing,
        LeadStatus? parsedStatus,
        QualificationDecision? parsedDecision
    )
    {
        if (parsedStatus.HasValue)
        {
            return parsedStatus.Value;
        }

        if (parsedDecision == QualificationDecision.Qualified)
        {
            return LeadStatus.Qualified;
        }

        if (parsedDecision == QualificationDecision.Disqualified)
        {
            return LeadStatus.Disqualified;
        }

        return existing.Status;
    }

    private static string MapLeadStatusToStageKey(LeadStatus status) =>
        status switch
        {
            LeadStatus.Working => "lead.working",
            LeadStatus.Qualified => "lead.qualified",
            LeadStatus.Converted => "lead.converted",
            LeadStatus.Disqualified => "lead.disqualified",
            _ => "lead.new",
        };

    private static HashSet<string> CollectPermissions(
        ICurrentUser? currentUser,
        IEnumerable<string> referencedPerms
    )
    {
        var granted = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (currentUser is null)
        {
            return granted;
        }

        foreach (var perm in referencedPerms)
        {
            if (currentUser.IsSystemProtectedUser || currentUser.HasPermission(perm))
            {
                granted.Add(perm);
            }
        }
        return granted;
    }
}
