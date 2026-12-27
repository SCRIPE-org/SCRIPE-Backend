using Core.Application.Common;
using Core.Application.Idempotency;
using CRM.Application.Abstractions;
using CRM.Application.Common;
using CRM.Application.DTOs.Activities;
using CRM.Domain.Entities;
using CRM.Domain.Enums;

namespace CRM.Application.Commands.Activities;

/// <summary>
/// Execution and validation helpers for <see cref="CreateActivityFollowUpCommandHandler"/>.
/// </summary>
public sealed partial class CreateActivityFollowUpCommandHandler
{
    private async Task<Error?> ValidateActivityAccessAsync(
        CrmSalesActivity activity,
        Guid tenantId,
        Guid callerUserId,
        CancellationToken ct
    )
    {
        var utcNow = DateTime.UtcNow;

        if (activity.LeadId.HasValue)
        {
            var lead = await _leadRepository.GetByIdAsync(activity.LeadId.Value, ct);
            if (
                lead == null
                || !await _visibilityPolicy.CanPerformActionOnRecordAsync(
                    lead,
                    tenantId,
                    callerUserId,
                    Array.Empty<Guid>(),
                    utcNow,
                    [OperationKey],
                    CrmGrantEntityType.Lead,
                    ct
                )
            )
            {
                return Error.Forbidden(
                    "CRM_ACCESS_DENIED",
                    "You do not have permission to attach follow-ups to this record."
                );
            }
        }

        if (activity.AccountId.HasValue)
        {
            var account = await _accountRepository.GetByIdAsync(activity.AccountId.Value, ct);
            if (
                account == null
                || !await _visibilityPolicy.CanPerformActionOnRecordAsync(
                    account,
                    tenantId,
                    callerUserId,
                    Array.Empty<Guid>(),
                    utcNow,
                    [OperationKey],
                    CrmGrantEntityType.Account,
                    ct
                )
            )
            {
                return Error.Forbidden(
                    "CRM_ACCESS_DENIED",
                    "You do not have permission to attach follow-ups to this record."
                );
            }
        }

        if (activity.OpportunityId.HasValue)
        {
            var opp = await _opportunityRepository.GetByIdAsync(activity.OpportunityId.Value, ct);
            if (
                opp == null
                || !await _visibilityPolicy.CanPerformActionOnRecordAsync(
                    opp,
                    tenantId,
                    callerUserId,
                    Array.Empty<Guid>(),
                    utcNow,
                    [OperationKey],
                    CrmGrantEntityType.Opportunity,
                    ct
                )
            )
            {
                return Error.Forbidden(
                    "CRM_ACCESS_DENIED",
                    "You do not have permission to attach follow-ups to this record."
                );
            }
        }

        return null;
    }

    private async Task<Result<FollowUpCreatedResponseDto>> ExecuteFollowUpCreationAsync(
        CrmSalesActivity activity,
        CreateActivityFollowUpCommand request,
        string trimmedTitle,
        string expectedFollowUpSummary,
        Guid entityId,
        string entityTypeKey,
        Guid tenantId,
        Guid callerUserId,
        Guid assigneeUserId,
        string keyHash,
        string payloadHash,
        CancellationToken ct
    )
    {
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
        var createdStatusResult = await _followUpTaskService.GetWorkItemStatusesAsync(
            new[] { workItemId },
            ct
        );
        var createdWorkItemStatus =
            createdStatusResult != null
            && createdStatusResult.IsSuccess
            && createdStatusResult.Value != null
            && createdStatusResult.Value.TryGetValue(workItemId, out var liveStatus)
                ? liveStatus
                : "Todo";

        var actorDisplayName = _currentUser.Username ?? "CRM User";
        var utcNow = DateTime.UtcNow;

        var followUpActivity = new CrmSalesActivity
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            LeadId = activity.LeadId,
            AccountId = activity.AccountId,
            OpportunityId = activity.OpportunityId,
            CanonicalContactId = activity.CanonicalContactId,
            ActivityKind = SalesActivityKind.FollowUpLinked,
            Summary = expectedFollowUpSummary,
            BodyText = request.Description?.Trim(),
            WorkItemRefId = workItemId,
            ActorUserId = callerUserId,
            ActorDisplaySnapshot = actorDisplayName,
            OccurredAtUtc = utcNow,
            IsActive = true,
        };

        await _activityRepository.AddAsync(followUpActivity, ct);

        var responseDto = MapToFollowUpResponse(
            followUpActivity,
            workItemId,
            createdWorkItemStatus,
            callerUserId,
            isReplay: false
        );

        if (_idempotencyStore is not null)
        {
            var receipt = new CrmIdempotencyReceipt
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                OperationKey = OperationKey,
                IdempotencyKeyHash = keyHash,
                PayloadHash = payloadHash,
                TargetEntityId = followUpActivity.Id,
                StatusCode = 201,
                ResponsePayloadJson = CrmIdempotencyHelper.SerializeSnapshot(responseDto),
                ExpiresAtUtc = utcNow.AddHours(24),
                ReplayCount = 0,
            };
            _idempotencyStore.AddReceipt(receipt);
        }

        var (savedPrimary, winningReceipt, raceError) =
            await CrmIdempotencyHelper.SaveWithRaceRecoveryAsync(
                _unitOfWork,
                _idempotencyStore,
                tenantId,
                OperationKey,
                keyHash,
                payloadHash,
                ct
            );

        if (!savedPrimary)
        {
            if (raceError is not null)
                return raceError;

            if (winningReceipt is not null)
                return await BuildReplayResponseAsync(winningReceipt, tenantId, callerUserId, ct);
        }

        return responseDto;
    }
}
