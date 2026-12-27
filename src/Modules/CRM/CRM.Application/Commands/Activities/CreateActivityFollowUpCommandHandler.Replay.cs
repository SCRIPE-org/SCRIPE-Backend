using Core.Application.Common;
using CRM.Application.Common;
using CRM.Application.DTOs.Activities;
using CRM.Application.Mapping;
using CRM.Domain.Entities;

namespace CRM.Application.Commands.Activities;

/// <summary>
/// Idempotent replay and DTO mapping helpers for <see cref="CreateActivityFollowUpCommandHandler"/>.
/// </summary>
public sealed partial class CreateActivityFollowUpCommandHandler
{
    private async Task<Result<FollowUpCreatedResponseDto>> BuildReplayResponseAsync(
        CrmIdempotencyReceipt receipt,
        Guid tenantId,
        Guid callerUserId,
        CancellationToken ct
    )
    {
        if (receipt.TargetEntityId.HasValue)
        {
            var existingFollowUp = await _activityRepository.GetByIdAsync(
                receipt.TargetEntityId.Value,
                ct
            );
            if (
                existingFollowUp is not null
                && existingFollowUp.TenantId == tenantId
                && !existingFollowUp.IsDeleted
                && existingFollowUp.WorkItemRefId.HasValue
            )
            {
                await _idempotencyStore!.UpdateReplayAsync(receipt.Id, DateTime.UtcNow, ct);
                return await BuildResponseFromActivityAsync(
                    existingFollowUp,
                    callerUserId,
                    isReplay: true,
                    ct
                );
            }
        }

        var snapshot = CrmIdempotencyHelper.TryDeserializeSnapshot<FollowUpCreatedResponseDto>(
            receipt.ResponsePayloadJson
        );
        if (snapshot is not null)
        {
            await _idempotencyStore!.UpdateReplayAsync(receipt.Id, DateTime.UtcNow, ct);
            return snapshot with
            {
                IsReplay = true,
                FollowUpActivity = snapshot.FollowUpActivity with { IsReplay = true },
            };
        }

        return Error.NotFound(
            "CRM_RECORD_NOT_FOUND",
            "The specified follow-up activity does not exist."
        );
    }

    private async Task<FollowUpCreatedResponseDto> BuildResponseFromActivityAsync(
        CrmSalesActivity existingFollowUp,
        Guid callerUserId,
        bool isReplay,
        CancellationToken ct
    )
    {
        var existingWorkItemId = existingFollowUp.WorkItemRefId!.Value;
        var statusResult = await _followUpTaskService.GetWorkItemStatusesAsync(
            new[] { existingWorkItemId },
            ct
        );
        var resolvedStatus =
            statusResult != null
            && statusResult.IsSuccess
            && statusResult.Value != null
            && statusResult.Value.TryGetValue(existingWorkItemId, out var st)
                ? st
                : "Todo";

        return MapToFollowUpResponse(
            existingFollowUp,
            existingWorkItemId,
            resolvedStatus,
            existingFollowUp.ActorUserId ?? callerUserId,
            isReplay
        );
    }

    private FollowUpCreatedResponseDto MapToFollowUpResponse(
        CrmSalesActivity followUpActivity,
        Guid workItemId,
        string workItemStatus,
        Guid actorUserId,
        bool isReplay
    )
    {
        var encWorkItemId = _idEncryption.Encrypt(workItemId);
        var model = followUpActivity.ToModel(
            _idEncryption,
            followUpActivity.BodyText,
            workItemStatus
        );
        var activityDto = new SalesActivityDto(
            ActivityId: model.ActivityId,
            LeadId: model.LeadId,
            AccountId: model.AccountId,
            OpportunityId: model.OpportunityId,
            CanonicalContactId: model.CanonicalContactId,
            ActivityKind: followUpActivity.ActivityKind,
            Summary: model.Summary,
            BodyText: model.BodyText,
            WorkItemRefId: encWorkItemId,
            WorkItemStatus: model.WorkItemStatus,
            CommunicationRefId: model.CommunicationRefId,
            CommunicationDeliveryStatus: model.CommunicationDeliveryStatus,
            ActorUserId: _idEncryption.Encrypt(actorUserId),
            ActorDisplaySnapshot: model.ActorDisplaySnapshot,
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
