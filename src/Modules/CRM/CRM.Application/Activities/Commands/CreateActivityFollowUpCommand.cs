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
) : IRequest<Result<FollowUpCreatedResponseDto>>;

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

        if (request.Title.Length > 200)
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
        else if (activity.AccountId.HasValue)
        {
            var account = await _accountRepository.GetByIdAsync(activity.AccountId.Value, ct);
            if (account == null || !_visibilityPolicy.IsVisible(account, tenantId.Value, callerUserId.Value, Array.Empty<Guid>(), activeGrants))
            {
                return Error.Forbidden("CRM_ACCESS_DENIED", "You do not have permission to attach follow-ups to this record.");
            }
        }
        else if (activity.OpportunityId.HasValue)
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

        // Create WorkManagement task
        var workItemResult = await _followUpTaskService.CreateFollowUpWorkItemAsync(
            crmEntityTypeKey: entityTypeKey,
            crmEntityId: entityId,
            title: request.Title.Trim(),
            description: request.Description?.Trim(),
            assigneeUserId: assigneeUserId,
            dueAtUtc: request.DueAtUtc,
            idempotencyKeyHash: Guid.NewGuid().ToString("N"),
            payloadHash: Guid.NewGuid().ToString("N"),
            ct: ct
        );

        if (!workItemResult.IsSuccess)
        {
            return workItemResult.Error;
        }

        var workItemId = workItemResult.Value;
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
            Summary = $"Follow-up scheduled: {request.Title.Trim()}",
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
            WorkItemStatus: "Todo",
            CommunicationRefId: null,
            CommunicationDeliveryStatus: null,
            ActorUserId: _idEncryption.Encrypt(callerUserId.Value),
            ActorDisplaySnapshot: followUpActivity.ActorDisplaySnapshot,
            OccurredAtUtc: followUpActivity.OccurredAtUtc,
            MaskedFieldKeys: Array.Empty<string>()
        );

        return new FollowUpCreatedResponseDto(
            WorkItemRefId: _idEncryption.Encrypt(workItemId),
            WorkItemStatus: "Todo",
            FollowUpActivity: activityDto
        );
    }
}
