using Core.Application.Common;
using CRM.Application.Common;
using CRM.Application.DTOs.Activities;
using CRM.Domain.Entities;
using CRM.Domain.Enums;

namespace CRM.Application.Commands.Activities;

/// <summary>
/// Idempotent replay and DTO mapping helpers for <see cref="CreateSalesActivityCommandHandler"/>.
/// </summary>
public sealed partial class CreateSalesActivityCommandHandler
{
    private async Task<Result<SalesActivityDto>> BuildReplayResponseAsync(
        CrmIdempotencyReceipt receipt,
        Guid tenantId,
        Guid callerUserId,
        CancellationToken ct
    )
    {
        if (receipt.TargetEntityId.HasValue)
        {
            var existingActivity = await _activityRepository.GetByIdAsync(
                receipt.TargetEntityId.Value,
                ct
            );
            if (
                existingActivity is null
                || existingActivity.TenantId != tenantId
                || existingActivity.IsDeleted
            )
            {
                return Error.NotFound(
                    "CRM_RECORD_NOT_FOUND",
                    "The specified activity does not exist."
                );
            }

            var activeGrants = await _visibilityPolicy.ResolveActiveGrantsAsync(
                tenantId,
                callerUserId,
                DateTime.UtcNow,
                null,
                ct
            );

            if (existingActivity.LeadId.HasValue)
            {
                var lead = await _leadRepository.GetByIdAsync(existingActivity.LeadId.Value, ct);
                if (
                    lead == null
                    || !_visibilityPolicy.IsVisible(
                        lead,
                        tenantId,
                        callerUserId,
                        Array.Empty<Guid>(),
                        activeGrants
                    )
                )
                {
                    return Error.Forbidden(
                        "CRM_ACCESS_DENIED",
                        "You do not have permission to log activities on this lead."
                    );
                }
            }

            if (existingActivity.AccountId.HasValue)
            {
                var account = await _accountRepository.GetByIdAsync(
                    existingActivity.AccountId.Value,
                    ct
                );
                if (
                    account == null
                    || !_visibilityPolicy.IsVisible(
                        account,
                        tenantId,
                        callerUserId,
                        Array.Empty<Guid>(),
                        activeGrants
                    )
                )
                {
                    return Error.Forbidden(
                        "CRM_ACCESS_DENIED",
                        "You do not have permission to log activities on this account."
                    );
                }
            }

            if (existingActivity.OpportunityId.HasValue)
            {
                var opp = await _opportunityRepository.GetByIdAsync(
                    existingActivity.OpportunityId.Value,
                    ct
                );
                if (
                    opp == null
                    || !_visibilityPolicy.IsVisible(
                        opp,
                        tenantId,
                        callerUserId,
                        Array.Empty<Guid>(),
                        activeGrants
                    )
                )
                {
                    return Error.Forbidden(
                        "CRM_ACCESS_DENIED",
                        "You do not have permission to log activities on this opportunity."
                    );
                }
            }

            await _idempotencyStore!.UpdateReplayAsync(receipt.Id, DateTime.UtcNow, ct);
            return MapToDto(
                existingActivity,
                existingActivity.ActorUserId ?? callerUserId,
                isReplay: true
            );
        }

        var snapshot = CrmIdempotencyHelper.TryDeserializeSnapshot<SalesActivityDto>(
            receipt.ResponsePayloadJson
        );
        if (snapshot is not null)
        {
            await _idempotencyStore!.UpdateReplayAsync(receipt.Id, DateTime.UtcNow, ct);
            return snapshot with { IsReplay = true };
        }

        return Error.NotFound("CRM_RECORD_NOT_FOUND", "The specified activity does not exist.");
    }

    private SalesActivityDto MapToDto(CrmSalesActivity activity, Guid actorUserId, bool isReplay)
    {
        var isComm =
            activity.ActivityKind == SalesActivityKind.CommunicationSent
            || activity.CommunicationRefId.HasValue;
        return new(
            ActivityId: _idEncryption.Encrypt(activity.Id),
            LeadId: activity.LeadId.HasValue ? _idEncryption.Encrypt(activity.LeadId.Value) : null,
            AccountId: activity.AccountId.HasValue
                ? _idEncryption.Encrypt(activity.AccountId.Value)
                : null,
            OpportunityId: activity.OpportunityId.HasValue
                ? _idEncryption.Encrypt(activity.OpportunityId.Value)
                : null,
            CanonicalContactId: activity.CanonicalContactId.HasValue
                ? _idEncryption.Encrypt(activity.CanonicalContactId.Value)
                : null,
            ActivityKind: activity.ActivityKind,
            Summary: activity.Summary,
            BodyText: activity.BodyText,
            WorkItemRefId: null,
            WorkItemStatus: null,
            CommunicationRefId: isComm
                ? _idEncryption.Encrypt(activity.CommunicationRefId ?? activity.Id)
                : null,
            CommunicationDeliveryStatus: isComm ? "Sent" : null,
            ActorUserId: _idEncryption.Encrypt(actorUserId),
            ActorDisplaySnapshot: activity.ActorDisplaySnapshot,
            OccurredAtUtc: activity.OccurredAtUtc,
            MaskedFieldKeys: Array.Empty<string>(),
            IsReplay: isReplay
        );
    }
}
