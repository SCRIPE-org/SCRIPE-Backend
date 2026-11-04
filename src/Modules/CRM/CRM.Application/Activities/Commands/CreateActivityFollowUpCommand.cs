using System.Security.Cryptography;
using System.Text;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Crm;
using Core.Application.Common;
using Core.Application.Idempotency;
using CRM.Application.Abstractions;
using CRM.Application.Activities.DTOs;
using CRM.Application.Authorization;
using CRM.Application.Common;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;
using FluentValidation;

namespace CRM.Application.Activities.Commands;

public sealed record CreateActivityFollowUpCommand(
    string ActivityId,
    string Title,
    string? Description,
    string AssigneeUserId,
    DateTime? DueAtUtc = null,
    string? IdempotencyKey = null
) : IRequest<Result<FollowUpCreatedResponseDto>>, IRequireFeature, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey(IdempotencyKey, allowNonceFallback: true);
    public bool AllowNonceFallback => true;
    public string RequiredFeatureName => "CRM.Activities.Enabled";
}

public sealed class CreateActivityFollowUpCommandValidator : AbstractValidator<CreateActivityFollowUpCommand>
{
    public CreateActivityFollowUpCommandValidator()
    {
        RuleFor(x => x.ActivityId)
            .NotEmpty().WithMessage("Activity ID is required.");

        RuleFor(x => x.Title)
            .NotEmpty().WithMessage("Follow-up title is required.")
            .MaximumLength(200).WithMessage("Follow-up title must be 200 characters or fewer.");

        RuleFor(x => x.IdempotencyKey)
            .NotEmpty().WithMessage("Idempotency-Key header is required.")
            .Length(8, 128).WithMessage("Idempotency-Key must be between 8 and 128 characters.");
    }
}

public sealed class CreateActivityFollowUpCommandHandler : IRequestHandler<CreateActivityFollowUpCommand, Result<FollowUpCreatedResponseDto>>
{
    private const string OperationKey = "crm.activities.create_follow_up";

    private readonly ICrmSalesActivityRepository _activityRepository;
    private readonly ICrmLeadRepository _leadRepository;
    private readonly ICrmAccountPartyRefRepository _accountRepository;
    private readonly ICrmOpportunityRepository _opportunityRepository;
    private readonly ICrmRecordVisibilityPolicy _visibilityPolicy;
    private readonly ICrmFollowUpTaskService _followUpTaskService;
    private readonly ICRMUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICrmIdempotencyStore? _idempotencyStore;

    public CreateActivityFollowUpCommandHandler(
        ICrmSalesActivityRepository activityRepository,
        ICrmLeadRepository leadRepository,
        ICrmAccountPartyRefRepository accountRepository,
        ICrmOpportunityRepository opportunityRepository,
        ICrmRecordVisibilityPolicy visibilityPolicy,
        ICrmFollowUpTaskService followUpTaskService,
        ICRMUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        ICrmIdempotencyStore? idempotencyStore = null)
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
        _idempotencyStore = idempotencyStore;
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

        var decActivityId = _idEncryption.TryDecrypt(request.ActivityId);
        if (!decActivityId.HasValue || decActivityId.Value == Guid.Empty)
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

        var decAssigneeId = !string.IsNullOrWhiteSpace(request.AssigneeUserId)
            ? _idEncryption.TryDecrypt(request.AssigneeUserId)
            : null;
        var assigneeUserId = decAssigneeId ?? callerUserId.Value;

        string keyHash;
        string payloadHash = IdempotencyFingerprint.ComputeFromFields(
            activity.Id,
            trimmedTitle,
            request.Description,
            assigneeUserId,
            request.DueAtUtc);

        if (_idempotencyStore is not null)
        {
            if (string.IsNullOrWhiteSpace(request.IdempotencyKey) ||
                request.IdempotencyKey.Trim().Length is < 8 or > 128)
            {
                return Error.Validation(
                    "CRM_IDEMPOTENCY_KEY_REQUIRED",
                    "A valid Idempotency-Key header (8-128 characters) is required.");
            }

            keyHash = CrmIdempotencyHelper.ComputeSha256(request.IdempotencyKey.Trim());
            var existingReceipt = await _idempotencyStore.GetReceiptAsync(
                tenantId.Value,
                OperationKey,
                keyHash,
                ct);

            if (existingReceipt is not null)
            {
                if (!CrmIdempotencyHelper.HashesMatch(existingReceipt.PayloadHash, payloadHash))
                {
                    return CrmIdempotencyHelper.PayloadMismatchError();
                }

                return await BuildReplayResponseAsync(existingReceipt, tenantId.Value, callerUserId.Value, ct);
            }
        }
        else
        {
            keyHash = Convert.ToHexStringLower(
                SHA256.HashData(Encoding.UTF8.GetBytes($"{tenantId.Value:N}:{activity.Id:N}:{trimmedTitle}")));
        }

        var entityTypeKey = activity.LeadId.HasValue ? "crm.lead"
            : activity.AccountId.HasValue ? "crm.account"
            : "crm.opportunity";

        var entityId = activity.LeadId ?? activity.AccountId ?? activity.OpportunityId ?? activity.Id;
        var expectedFollowUpSummary = $"Follow-up scheduled: {trimmedTitle}";

        // Fallback parent activity check when idempotency store is not injected or for duplicate summary guard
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
            return await BuildResponseFromActivityAsync(existingFollowUp, callerUserId.Value, isReplay: true, ct);
        }

        // Create WorkManagement task
        var workItemResult = await _followUpTaskService.CreateFollowUpWorkItemAsync(
            crmEntityTypeKey: entityTypeKey,
            crmEntityId: entityId,
            title: trimmedTitle,
            description: request.Description?.Trim(),
            assigneeUserId: assigneeUserId,
            dueAtUtc: request.DueAtUtc,
            idempotencyKeyHash: keyHash,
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
        var utcNow = DateTime.UtcNow;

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
            OccurredAtUtc = utcNow,
            IsActive = true
        };

        await _activityRepository.AddAsync(followUpActivity, ct);

        var responseDto = MapToFollowUpResponse(followUpActivity, workItemId, createdWorkItemStatus, callerUserId.Value, isReplay: false);

        if (_idempotencyStore is not null)
        {
            var receipt = new CrmIdempotencyReceipt
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId.Value,
                OperationKey = OperationKey,
                IdempotencyKeyHash = keyHash,
                PayloadHash = payloadHash,
                TargetEntityId = followUpActivity.Id,
                StatusCode = 201,
                ResponsePayloadJson = CrmIdempotencyHelper.SerializeSnapshot(responseDto),
                ExpiresAtUtc = utcNow.AddHours(24),
                ReplayCount = 0
            };
            _idempotencyStore.AddReceipt(receipt);
        }

        var (savedPrimary, winningReceipt, raceError) = await CrmIdempotencyHelper.SaveWithRaceRecoveryAsync(
            _unitOfWork,
            _idempotencyStore,
            tenantId.Value,
            OperationKey,
            keyHash,
            payloadHash,
            ct);

        if (!savedPrimary)
        {
            if (raceError is not null)
                return raceError;

            if (winningReceipt is not null)
                return await BuildReplayResponseAsync(winningReceipt, tenantId.Value, callerUserId.Value, ct);
        }

        return responseDto;
    }

    private async Task<Result<FollowUpCreatedResponseDto>> BuildReplayResponseAsync(
        CrmIdempotencyReceipt receipt,
        Guid tenantId,
        Guid callerUserId,
        CancellationToken ct)
    {
        if (receipt.TargetEntityId.HasValue)
        {
            var existingFollowUp = await _activityRepository.GetByIdAsync(receipt.TargetEntityId.Value, ct);
            if (existingFollowUp is not null &&
                existingFollowUp.TenantId == tenantId &&
                !existingFollowUp.IsDeleted &&
                existingFollowUp.WorkItemRefId.HasValue)
            {
                await _idempotencyStore!.UpdateReplayAsync(receipt.Id, DateTime.UtcNow, ct);
                return await BuildResponseFromActivityAsync(existingFollowUp, callerUserId, isReplay: true, ct);
            }
        }

        var snapshot = CrmIdempotencyHelper.TryDeserializeSnapshot<FollowUpCreatedResponseDto>(receipt.ResponsePayloadJson);
        if (snapshot is not null)
        {
            await _idempotencyStore!.UpdateReplayAsync(receipt.Id, DateTime.UtcNow, ct);
            return snapshot with
            {
                IsReplay = true,
                FollowUpActivity = snapshot.FollowUpActivity with { IsReplay = true }
            };
        }

        return Error.NotFound("CRM_RECORD_NOT_FOUND", "The specified follow-up activity does not exist.");
    }

    private async Task<FollowUpCreatedResponseDto> BuildResponseFromActivityAsync(
        CrmSalesActivity existingFollowUp,
        Guid callerUserId,
        bool isReplay,
        CancellationToken ct)
    {
        var existingWorkItemId = existingFollowUp.WorkItemRefId!.Value;
        var statusResult = await _followUpTaskService.GetWorkItemStatusesAsync(new[] { existingWorkItemId }, ct);
        var resolvedStatus = statusResult != null &&
                             statusResult.IsSuccess &&
                             statusResult.Value != null &&
                             statusResult.Value.TryGetValue(existingWorkItemId, out var st)
            ? st
            : "Todo";

        return MapToFollowUpResponse(
            existingFollowUp,
            existingWorkItemId,
            resolvedStatus,
            existingFollowUp.ActorUserId ?? callerUserId,
            isReplay);
    }

    private FollowUpCreatedResponseDto MapToFollowUpResponse(
        CrmSalesActivity followUpActivity,
        Guid workItemId,
        string workItemStatus,
        Guid actorUserId,
        bool isReplay)
    {
        var encWorkItemId = _idEncryption.Encrypt(workItemId);
        var activityDto = new SalesActivityDto(
            ActivityId: _idEncryption.Encrypt(followUpActivity.Id),
            LeadId: followUpActivity.LeadId.HasValue ? _idEncryption.Encrypt(followUpActivity.LeadId.Value) : null,
            AccountId: followUpActivity.AccountId.HasValue ? _idEncryption.Encrypt(followUpActivity.AccountId.Value) : null,
            OpportunityId: followUpActivity.OpportunityId.HasValue ? _idEncryption.Encrypt(followUpActivity.OpportunityId.Value) : null,
            PartyId: followUpActivity.PartyId.HasValue ? _idEncryption.Encrypt(followUpActivity.PartyId.Value) : null,
            ActivityKind: followUpActivity.ActivityKind,
            Summary: followUpActivity.Summary,
            BodyText: followUpActivity.BodyText,
            WorkItemRefId: encWorkItemId,
            WorkItemStatus: workItemStatus,
            CommunicationRefId: null,
            CommunicationDeliveryStatus: null,
            ActorUserId: _idEncryption.Encrypt(actorUserId),
            ActorDisplaySnapshot: followUpActivity.ActorDisplaySnapshot,
            OccurredAtUtc: followUpActivity.OccurredAtUtc,
            MaskedFieldKeys: Array.Empty<string>(),
            IsReplay: isReplay
        );

        return new FollowUpCreatedResponseDto(
            WorkItemRefId: encWorkItemId,
            WorkItemStatus: workItemStatus,
            FollowUpActivity: activityDto,
            IsReplay: isReplay
        );
    }
}
