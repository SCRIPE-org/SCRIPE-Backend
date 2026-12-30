using System.Text.Json;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Domain.Enums;
using CRM.Application.Abstractions;
using CRM.Application.Authorization;
using CRM.Application.DTOs.Opportunities;
using CRM.Application.DTOs.Workflows;
using CRM.Application.Services;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;

namespace CRM.Application.Commands.Opportunities;

/// <summary>
/// Records a server-authoritative, payload-bound commercial approval decision for an opportunity
/// stage transition. Verifies caller authority against configured <c>pipe_role:*</c> queues,
/// HRMS/OrganizationCore principals, and monetary approval thresholds, logs an immutable
/// <see cref="CrmSalesActivity"/> audit entry, and dispatches bilingual owner notifications.
/// </summary>
public sealed class RecordOpportunityApprovalCommandHandler
    : IRequestHandler<RecordOpportunityApprovalCommand, Result<CrmApprovalDecisionDto>>
{
    private readonly ICrmOpportunityRepository _opportunityRepository;
    private readonly ICrmApprovalDecisionRepository _approvalRepository;
    private readonly ICRMUnitOfWork _unitOfWork;
    private readonly ICrmRecordVisibilityPolicy _visibilityPolicy;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICrmSalesActivityRepository? _activityRepository;
    private readonly CrmStageGovernanceDependencies? _governanceDependencies;

    public RecordOpportunityApprovalCommandHandler(
        ICrmOpportunityRepository opportunityRepository,
        ICrmApprovalDecisionRepository approvalRepository,
        ICRMUnitOfWork unitOfWork,
        ICrmRecordVisibilityPolicy visibilityPolicy,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        ICrmSalesActivityRepository? activityRepository = null,
        CrmStageGovernanceDependencies? governanceDependencies = null
    )
    {
        _opportunityRepository = opportunityRepository;
        _approvalRepository = approvalRepository;
        _unitOfWork = unitOfWork;
        _visibilityPolicy = visibilityPolicy;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _activityRepository = activityRepository;
        _governanceDependencies = governanceDependencies;
    }

    public async Task<Result<CrmApprovalDecisionDto>> Handle(
        RecordOpportunityApprovalCommand request,
        CancellationToken ct
    )
    {
        var tenantId = _currentUser.EffectiveTenantId;
        var callerUserId = _currentUser.Id;
        if (!tenantId.HasValue || tenantId.Value == Guid.Empty)
            return Error.Forbidden(
                "CRM_TENANT_CONTEXT_REQUIRED",
                "A valid tenant context is required."
            );
        if (!callerUserId.HasValue || callerUserId.Value == Guid.Empty)
            return Error.Unauthorized(
                "NotAuthenticated",
                "An authenticated user context is required."
            );
        if (
            !_currentUser.IsSystemProtectedUser
            && !_currentUser.HasPermission("crm.approvals.decide")
        )
            return Error.Forbidden(
                "CRM_FORBIDDEN",
                "Missing required permission: crm.approvals.decide."
            );

        if (
            !CrmViewNarrowingComposer.TryResolveWireGuid(
                request.OpportunityId,
                _idEncryption,
                out var oppId
            )
        )
            return Error.Validation(
                "CRM_INVALID_OPPORTUNITY_ID",
                "Invalid opportunity identifier."
            );
        if (string.IsNullOrWhiteSpace(request.ToStageKey))
            return Error.Validation("CRM_TARGET_STAGE_REQUIRED", "ToStageKey is required.");
        if (string.IsNullOrWhiteSpace(request.RoleKey))
            return Error.Validation("CRM_ROLE_KEY_REQUIRED", "RoleKey is required.");
        if (
            !Enum.TryParse<CrmApprovalDecisionStatus>(
                request.Status?.Trim(),
                ignoreCase: true,
                out var status
            )
            || status == CrmApprovalDecisionStatus.Pending
        )
            return Error.Validation(
                "CRM_INVALID_APPROVAL_STATUS",
                "Status must be Approved or Rejected."
            );

        var opp = await _opportunityRepository.GetByIdAsync(oppId, ct);
        if (opp is null || opp.IsDeleted || opp.TenantId != tenantId.Value)
            return Error.NotFound("NotFound", "Opportunity was not found.");

        var canView = await _visibilityPolicy.CanViewRecordAsync(
            opp,
            tenantId.Value,
            callerUserId.Value,
            Array.Empty<Guid>(),
            DateTime.UtcNow,
            CrmGrantEntityType.Opportunity,
            ct
        );
        if (!canView)
            return Error.NotFound("NotFound", "Opportunity was not found.");

        var roleKey = request.RoleKey.Trim();
        var currencyCode = opp.CurrencyCode ?? "SAR";

        IReadOnlyList<CrmWorkflowRoleDefinition> configuredRoles =
            Array.Empty<CrmWorkflowRoleDefinition>();
        if (_governanceDependencies?.SettingsRepository is not null)
        {
            var tenantSettings =
                await _governanceDependencies.SettingsRepository.GetOrCreateTenantSettingsAsync(
                    tenantId.Value,
                    ct
                );
            configuredRoles = CrmWorkflowPrincipalResolver.ParseConfiguredRoles(
                tenantSettings?.CustomFieldsConfigJson,
                _idEncryption
            );
        }

        var callerTeamIds = _governanceDependencies?.TeamMembershipReader is not null
            ? await _governanceDependencies.TeamMembershipReader.GetMemberTeamIdsAsync(
                tenantId.Value,
                callerUserId.Value,
                ct
            )
            : null;
        var callerEffectiveRoles = CrmWorkflowPrincipalResolver.ResolveCallerWorkflowRoles(
            _currentUser,
            configuredRoles,
            _idEncryption,
            callerTeamIds
        );
        var oppGrants = await _visibilityPolicy.ResolveActiveGrantsAsync(
            tenantId.Value,
            callerUserId.Value,
            DateTime.UtcNow,
            CrmGrantEntityType.Opportunity,
            ct
        );
        var isPipelineManager =
            opp.PipelineId != Guid.Empty
            && (oppGrants?.ManagedPipelineIds?.Contains(opp.PipelineId) ?? false);
        var (ownerManagerUserId, teamLeadUserId) =
            await CrmWorkflowPrincipalResolver.ResolveOrgPrincipalsAsync(
                tenantId.Value,
                opp.OwnerUserId,
                opp.OwnerTeamId,
                _governanceDependencies?.StaffReader,
                _governanceDependencies?.TeamMembershipReader,
                ct
            );

        var authorityError = CrmWorkflowPrincipalResolver.ValidateApprovalAuthority(
            roleKey,
            opp.EstimatedAmount,
            currencyCode,
            _currentUser,
            configuredRoles,
            callerEffectiveRoles,
            ownerManagerUserId,
            teamLeadUserId,
            opp.OwnerUserId,
            opp.CreatedBy,
            isPipelineManager
        );
        if (authorityError is not null)
            return authorityError;

        Guid? transitionId = null;
        if (!string.IsNullOrWhiteSpace(request.TransitionId))
        {
            if (
                CrmViewNarrowingComposer.TryResolveWireGuid(
                    request.TransitionId,
                    _idEncryption,
                    out var parsedTransitionId
                )
            )
                transitionId = parsedTransitionId;
        }

        var fromStage = opp.StageKey ?? string.Empty;
        var toStage = request.ToStageKey.Trim();
        var payloadHash = CrmWorkflowPrincipalResolver.ComputeApprovalPayloadHash(
            tenantId.Value,
            opp.Id,
            fromStage,
            toStage,
            roleKey,
            opp.EstimatedAmount,
            opp.CurrencyCode
        );
        var utcNow = DateTime.UtcNow;

        var decision = new CrmApprovalDecision
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId.Value,
            OpportunityId = opp.Id,
            PipelineId = opp.PipelineId,
            TransitionId = transitionId,
            FromStageKey = fromStage,
            ToStageKey = toStage,
            RoleKey = roleKey,
            ApproverUserId = callerUserId.Value,
            Status = status,
            AmountSnapshot = opp.EstimatedAmount,
            CurrencyCode = currencyCode,
            DecisionNotes = string.IsNullOrWhiteSpace(request.DecisionNotes)
                ? null
                : request.DecisionNotes.Trim(),
            PayloadHash = payloadHash,
            DecidedAtUtc = utcNow,
        };

        await _approvalRepository.AddAsync(decision, ct);

        if (_activityRepository is not null)
        {
            var activity = new CrmSalesActivity
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId.Value,
                OpportunityId = opp.Id,
                AccountId = opp.AccountId,
                LeadId = opp.LeadId,
                CanonicalContactId = opp.CanonicalContactId,
                ActivityKind = SalesActivityKind.Note,
                Summary = $"Stage approval {status}: {fromStage} → {toStage} ({roleKey})",
                BodyText = decision.DecisionNotes
                    ?? $"Approval decision '{status}' recorded for transition {fromStage} → {toStage} at {opp.EstimatedAmount:0.00} {currencyCode}.",
                MetadataJson = JsonSerializer.Serialize(
                    new
                    {
                        eventType = "approval_decision",
                        decisionId = decision.Id,
                        status = status.ToString(),
                        roleKey,
                        fromStageKey = fromStage,
                        toStageKey = toStage,
                        amountSnapshot = opp.EstimatedAmount,
                        currencyCode,
                    }
                ),
                ContainsPii = false,
                ActorUserId = callerUserId.Value,
                ActorDisplaySnapshot = _currentUser.Username ?? "Approver",
                OccurredAtUtc = utcNow,
                IsActive = true,
            };
            await _activityRepository.AddAsync(activity, ct);
        }

        await _unitOfWork.SaveChangesAsync(ct);

        if (
            _governanceDependencies?.NotificationService is not null
            && opp.OwnerUserId.HasValue
            && opp.OwnerUserId.Value != Guid.Empty
            && opp.OwnerUserId.Value != callerUserId.Value
        )
        {
            var actorLabel = _currentUser.Username ?? "Approver";
            var isApproved = status == CrmApprovalDecisionStatus.Approved;
            var encryptedOppId = _idEncryption.Encrypt(opp.Id);
            await _governanceDependencies.NotificationService.SendAsync(
                title: isApproved
                    ? $"Deal Approval Granted: {opp.Title}"
                    : $"Deal Approval Rejected: {opp.Title}",
                body: isApproved
                    ? $"{actorLabel} approved moving \"{opp.Title}\" to {toStage} ({roleKey})."
                    : $"{actorLabel} rejected moving \"{opp.Title}\" to {toStage} ({roleKey}).",
                type: isApproved ? NotificationType.Success : NotificationType.Warning,
                target: NotificationTarget.User,
                userId: opp.OwnerUserId.Value,
                tenantId: tenantId.Value,
                category: NotificationCategory.General,
                actionUrl: $"/crm/opportunities/{encryptedOppId}",
                ct: ct,
                idempotencyKey: $"crm:opp:approval:{decision.Id:N}",
                titleEn: isApproved
                    ? $"Deal Approval Granted: {opp.Title}"
                    : $"Deal Approval Rejected: {opp.Title}",
                titleAr: isApproved
                    ? $"تمت الموافقة على انتقال الصفقة: {opp.Title}"
                    : $"تم رفض انتقال الصفقة: {opp.Title}",
                bodyEn: isApproved
                    ? $"{actorLabel} approved moving \"{opp.Title}\" to {toStage} ({roleKey})."
                    : $"{actorLabel} rejected moving \"{opp.Title}\" to {toStage} ({roleKey}).",
                bodyAr: isApproved
                    ? $"وافق {actorLabel} على نقل الصفقة \"{opp.Title}\" إلى مرحلة {toStage} ({roleKey})."
                    : $"رفض {actorLabel} نقل الصفقة \"{opp.Title}\" إلى مرحلة {toStage} ({roleKey})."
            );
        }

        return Result.Success(
            new CrmApprovalDecisionDto(
                Id: _idEncryption.Encrypt(decision.Id),
                OpportunityId: _idEncryption.Encrypt(decision.OpportunityId),
                PipelineId: decision.PipelineId.HasValue
                    ? _idEncryption.Encrypt(decision.PipelineId.Value)
                    : null,
                TransitionId: decision.TransitionId.HasValue
                    ? _idEncryption.Encrypt(decision.TransitionId.Value)
                    : null,
                FromStageKey: decision.FromStageKey,
                ToStageKey: decision.ToStageKey,
                RoleKey: decision.RoleKey,
                ApproverUserId: _idEncryption.Encrypt(decision.ApproverUserId),
                Status: decision.Status.ToString(),
                AmountSnapshot: decision.AmountSnapshot,
                CurrencyCode: decision.CurrencyCode,
                DecisionNotes: decision.DecisionNotes,
                PayloadHash: decision.PayloadHash,
                DecidedAtUtc: decision.DecidedAtUtc
            )
        );
    }
}
