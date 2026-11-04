using System.Security.Cryptography;
using System.Text;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Crm;
using Core.Application.Common;
using CRM.Application.Abstractions;
using CRM.Application.Activities.DTOs;
using CRM.Application.Authorization;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;

namespace CRM.Application.Activities.Commands;

public sealed record CreateActivityFollowUpCommand(
    string ActivityId,
    string Title,
    string? Description,
    string AssigneeUserId,
    DateTime? DueAtUtc = null
) : IRequest<Result<FollowUpCreatedResponseDto>>, IRequireFeature
{
    public string RequiredFeatureName => "CRM.Activities.Enabled";
}

public sealed class CreateActivityFollowUpCommandHandler : IRequestHandler<CreateActivityFollowUpCommand, Result<FollowUpCreatedResponseDto>>
{
    private readonly ICrmSalesActivityRepository _activityRepository;
    private readonly ICrmLeadRepository _leadRepository;
    private readonly ICrmAccountPartyRefRepository _accountRepository;
    private readonly ICrmOpportunityRepository _opportunityRepository;
    private readonly ICrmRecordVisibilityPolicy _visibilityPolicy;
    private readonly ICrmFollowUpTaskService _followUpTaskService;
    private readonly ICRMUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;

    public CreateActivityFollowUpCommandHandler(
        ICrmSalesActivityRepository activityRepository,
        ICrmLeadRepository leadRepository,
        ICrmAccountPartyRefRepository accountRepository,
        ICrmOpportunityRepository opportunityRepository,
        ICrmRecordVisibilityPolicy visibilityPolicy,
        ICrmFollowUpTaskService followUpTaskService,
        ICRMUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption)
    {
        _activityRepository = activityRepository;
        _leadRepository = leadRepository;
        _accountRepository = accountRepository;
        _opportunityRepository = opportunityRepository;
        _visibilityPolicy = visibilityPolicy;
        _followUpTaskService = followUpTaskService;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
    }

    public async Task<Result<FollowUpCreatedResponseDto>> Handle(CreateActivityFollowUpCommand request, CancellationToken ct)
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

        if (string.IsNullOrWhiteSpace(request.Title))
        {
            return Error.Validation("CRM_FOLLOWUP_TITLE_REQUIRED", "Follow-up title is required.");
        }

        var trimmedTitle = request.Title.Trim();
        if (trimmedTitle.Length > 200)
        {
            return Error.Validation("CRM_FOLLOWUP_TITLE_TOO_LONG", "Follow-up title must be 200 characters or fewer.");
        }

        var decActivityId = _idEncryption.TryDecrypt(request.ActivityId) ?? (Guid.TryParse(request.ActivityId, out var ga) ? ga : null);
        if (!decActivityId.HasValue)
        {
            return Error.NotFound("CRM_RECORD_NOT_FOUND", "The specified activity does not exist.");
        }

        var activity = await _activityRepository.GetByIdAsync(decActivityId.Value, ct);
        if (activity == null || activity.TenantId != tenantId.Value || activity.IsDeleted)
        {
            return Error.NotFound("CRM_RECORD_NOT_FOUND", "The specified activity does not exist.");
        }

        // Verify parent visibility under D4/B
        var activeGrants = await _visibilityPolicy.ResolveActiveGrantsAsync(
            tenantId.Value,
            callerUserId.Value,
            DateTime.UtcNow,
            null,
            ct);

        if (activity.LeadId.HasValue)
        {
            var lead = await _leadRepository.GetByIdAsync(activity.LeadId.Value, ct);
            if (lead == null || !_visibilityPolicy.IsVisible(lead, tenantId.Value, callerUserId.Value, Array.Empty<Guid>(), activeGrants))
            {
                return Error.Forbidden("CRM_ACCESS_DENIED", "You do not have permission to attach follow-ups to this record.");
            }
        }

        if (activity.AccountId.HasValue)
        {
            var account = await _accountRepository.GetByIdAsync(activity.AccountId.Value, ct);
            if (account == null || !_visibilityPolicy.IsVisible(account, tenantId.Value, callerUserId.Value, Array.Empty<Guid>(), activeGrants))
            {
                return Error.Forbidden("CRM_ACCESS_DENIED", "You do not have permission to attach follow-ups to this record.");
            }
        }

        if (activity.OpportunityId.HasValue)
        {
            var opp = await _opportunityRepository.GetByIdAsync(activity.OpportunityId.Value, ct);
            if (opp == null || !_visibilityPolicy.IsVisible(opp, tenantId.Value, callerUserId.Value, Array.Empty<Guid>(), activeGrants))
            {
                return Error.Forbidden("CRM_ACCESS_DENIED", "You do not have permission to attach follow-ups to this record.");
            }
        }

        var decAssigneeId = _idEncryption.TryDecrypt(request.AssigneeUserId) ?? (Guid.TryParse(request.AssigneeUserId, out var gu) ? gu : null);
        var assigneeUserId = decAssigneeId ?? callerUserId.Value;

        var entityTypeKey = activity.LeadId.HasValue ? "crm.lead"
            : activity.AccountId.HasValue ? "crm.account"
            : "crm.opportunity";

        var entityId = activity.LeadId ?? activity.AccountId ?? activity.OpportunityId ?? activity.Id;
        var expectedFollowUpSummary = $"Follow-up scheduled: {trimmedTitle}";

        // Idempotent retry check: if a FollowUpLinked activity with the same summary already exists on this parent record, return it without duplicating
        var existingParentActivities = await _activityRepository.GetActivitiesByParentAsync(
            activity.LeadId,
            activity.AccountId,
            activity.OpportunityId,
            ct);

        var existingFollowUp = existingParentActivities?.FirstOrDefault(a =>
            a.TenantId == tenantId.Value &&
            !a.IsDeleted &&
            a.ActivityKind == SalesActivityKind.FollowUpLinked &&
            a.WorkItemRefId.HasValue &&
            string.Equals(a.Summary, expectedFollowUpSummary, StringComparison.Ordinal));

        if (existingFollowUp != null && existingFollowUp.WorkItemRefId.HasValue)
        {
            var existingWorkItemId = existingFollowUp.WorkItemRefId.Value;
            var statusResult = await _followUpTaskService.GetWorkItemStatusesAsync(new[] { existingWorkItemId }, ct);
            var resolvedStatus = statusResult != null &&
                                 statusResult.IsSuccess &&
                                 statusResult.Value != null &&
                                 statusResult.Value.TryGetValue(existingWorkItemId, out var st)
                ? st
                : "Todo";

            var existingDto = new SalesActivityDto(
                ActivityId: _idEncryption.Encrypt(existingFollowUp.Id),
                LeadId: existingFollowUp.LeadId.HasValue ? _idEncryption.Encrypt(existingFollowUp.LeadId.Value) : null,
                AccountId: existingFollowUp.AccountId.HasValue ? _idEncryption.Encrypt(existingFollowUp.AccountId.Value) : null,
                OpportunityId: existingFollowUp.OpportunityId.HasValue ? _idEncryption.Encrypt(existingFollowUp.OpportunityId.Value) : null,
                PartyId: existingFollowUp.PartyId.HasValue ? _idEncryption.Encrypt(existingFollowUp.PartyId.Value) : null,
                ActivityKind: existingFollowUp.ActivityKind,
                Summary: existingFollowUp.Summary,
                BodyText: existingFollowUp.BodyText,
                WorkItemRefId: _idEncryption.Encrypt(existingWorkItemId),
                WorkItemStatus: resolvedStatus,
                CommunicationRefId: null,
                CommunicationDeliveryStatus: null,
                ActorUserId: existingFollowUp.ActorUserId.HasValue ? _idEncryption.Encrypt(existingFollowUp.ActorUserId.Value) : null,
                ActorDisplaySnapshot: existingFollowUp.ActorDisplaySnapshot,
                OccurredAtUtc: existingFollowUp.OccurredAtUtc,
                MaskedFieldKeys: Array.Empty<string>()
            );

            return new FollowUpCreatedResponseDto(
                WorkItemRefId: _idEncryption.Encrypt(existingWorkItemId),
                WorkItemStatus: resolvedStatus,
                FollowUpActivity: existingDto
            );
        }

        var idempotencyKeyHash = Convert.ToHexStringLower(
            SHA256.HashData(Encoding.UTF8.GetBytes($"{tenantId.Value:N}:{activity.Id:N}:{trimmedTitle}")));
        var payloadHash = Convert.ToHexStringLower(
            SHA256.HashData(Encoding.UTF8.GetBytes($"{trimmedTitle}:{request.Description?.Trim()}:{assigneeUserId:N}:{request.DueAtUtc:O}")));

        // Create WorkManagement task
        var workItemResult = await _followUpTaskService.CreateFollowUpWorkItemAsync(
            crmEntityTypeKey: entityTypeKey,
            crmEntityId: entityId,
            title: trimmedTitle,
            description: request.Description?.Trim(),
            assigneeUserId: assigneeUserId,
            dueAtUtc: request.DueAtUtc,
            idempotencyKeyHash: idempotencyKeyHash,
            payloadHash: payloadHash,
            ct: ct
        );

        if (!workItemResult.IsSuccess)
        {
            return workItemResult.Error;
        }

        var workItemId = workItemResult.Value;
        var createdStatusResult = await _followUpTaskService.GetWorkItemStatusesAsync(new[] { workItemId }, ct);
        var createdWorkItemStatus = createdStatusResult != null &&
                                    createdStatusResult.IsSuccess &&
                                    createdStatusResult.Value != null &&
                                    createdStatusResult.Value.TryGetValue(workItemId, out var liveStatus)
            ? liveStatus
            : "Todo";

        var actorDisplayName = _currentUser.Username ?? "CRM User";

        // Create FollowUpLinked activity
        var followUpActivity = new CrmSalesActivity
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId.Value,
            LeadId = activity.LeadId,
            AccountId = activity.AccountId,
            OpportunityId = activity.OpportunityId,
            PartyId = activity.PartyId,
            ActivityKind = SalesActivityKind.FollowUpLinked,
            Summary = expectedFollowUpSummary,
            BodyText = request.Description?.Trim(),
            WorkItemRefId = workItemId,
            ActorUserId = callerUserId.Value,
            ActorDisplaySnapshot = actorDisplayName,
            OccurredAtUtc = DateTime.UtcNow,
            IsActive = true
        };

        await _activityRepository.AddAsync(followUpActivity, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        var activityDto = new SalesActivityDto(
            ActivityId: _idEncryption.Encrypt(followUpActivity.Id),
            LeadId: followUpActivity.LeadId.HasValue ? _idEncryption.Encrypt(followUpActivity.LeadId.Value) : null,
            AccountId: followUpActivity.AccountId.HasValue ? _idEncryption.Encrypt(followUpActivity.AccountId.Value) : null,
            OpportunityId: followUpActivity.OpportunityId.HasValue ? _idEncryption.Encrypt(followUpActivity.OpportunityId.Value) : null,
            PartyId: followUpActivity.PartyId.HasValue ? _idEncryption.Encrypt(followUpActivity.PartyId.Value) : null,
            ActivityKind: followUpActivity.ActivityKind,
            Summary: followUpActivity.Summary,
            BodyText: followUpActivity.BodyText,
            WorkItemRefId: _idEncryption.Encrypt(workItemId),
            WorkItemStatus: createdWorkItemStatus,
            CommunicationRefId: null,
            CommunicationDeliveryStatus: null,
            ActorUserId: _idEncryption.Encrypt(callerUserId.Value),
            ActorDisplaySnapshot: followUpActivity.ActorDisplaySnapshot,
            OccurredAtUtc: followUpActivity.OccurredAtUtc,
            MaskedFieldKeys: Array.Empty<string>()
        );

        return new FollowUpCreatedResponseDto(
            WorkItemRefId: _idEncryption.Encrypt(workItemId),
            WorkItemStatus: createdWorkItemStatus,
            FollowUpActivity: activityDto
        );
    }
}
