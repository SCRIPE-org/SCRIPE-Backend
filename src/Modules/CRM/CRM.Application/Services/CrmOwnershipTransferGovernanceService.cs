using System.Text.Json;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Domain.Enums;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;

namespace CRM.Application.Services;

/// <summary>
/// Enforces enterprise danger-action governance for CRM ownership transfers:
/// requires a substantive audit reason whenever an operator displaces another user's active ownership,
/// records an immutable <see cref="CrmSalesActivity"/> audit entry inside the mutation transaction,
/// and dispatches bilingual warning/info notifications to both the displaced owner and the new assignee.
/// </summary>
public static class CrmOwnershipTransferGovernanceService
{
    public const int MinAuditReasonLength = 5;

    /// <summary>
    /// Returns <c>true</c> when the transfer displaces an existing active owner other than the caller.
    /// </summary>
    public static bool IsCrossOwnerTakeover(
        Guid? previousOwnerId,
        Guid newOwnerId,
        Guid callerUserId
    ) =>
        previousOwnerId.HasValue
        && previousOwnerId.Value != Guid.Empty
        && previousOwnerId.Value != newOwnerId
        && previousOwnerId.Value != callerUserId;

    /// <summary>
    /// Validates that cross-owner reassignments include a mandatory audit reason.
    /// </summary>
    public static Error? ValidateDangerTransfer(
        Guid? previousOwnerId,
        Guid newOwnerId,
        Guid callerUserId,
        string? assignmentReason
    )
    {
        if (!IsCrossOwnerTakeover(previousOwnerId, newOwnerId, callerUserId))
            return null;

        var trimmed = assignmentReason?.Trim();
        if (string.IsNullOrWhiteSpace(trimmed) || trimmed.Length < MinAuditReasonLength)
        {
            return Error.Validation(
                "CRM_REASSIGNMENT_REASON_REQUIRED",
                $"Reassigning another user's record is a governed action and requires an audit reason (minimum {MinAuditReasonLength} characters)."
            );
        }

        return null;
    }

    /// <summary>
    /// Appends an immutable ownership transfer audit activity inside the current unit of work.
    /// </summary>
    public static async Task RecordOwnershipAuditActivityAsync(
        ICrmSalesActivityRepository? activityRepository,
        Guid tenantId,
        string entityKind,
        Guid recordId,
        Guid? opportunityId,
        Guid? leadId,
        Guid? accountId,
        Guid? canonicalContactId,
        Guid? previousOwnerId,
        Guid newOwnerId,
        Guid? previousTeamId,
        Guid? newTeamId,
        Guid callerUserId,
        string actorDisplayName,
        string? newOwnerDisplayName,
        string? assignmentReason,
        CancellationToken ct
    )
    {
        if (activityRepository is null)
            return;

        if (previousOwnerId == newOwnerId && previousTeamId == newTeamId)
            return;

        var trimmedReason = string.IsNullOrWhiteSpace(assignmentReason)
            ? null
            : assignmentReason.Trim();
        var isCrossOwner = IsCrossOwnerTakeover(previousOwnerId, newOwnerId, callerUserId);
        var targetLabel = string.IsNullOrWhiteSpace(newOwnerDisplayName)
            ? newOwnerId.ToString("D")
            : newOwnerDisplayName;

        var summary = isCrossOwner
            ? $"Ownership reassigned to {targetLabel}"
            : $"Ownership assigned to {targetLabel}";
        var body = trimmedReason is not null
            ? $"{actorDisplayName} transferred {entityKind} ownership to {targetLabel}. Reason: {trimmedReason}"
            : $"{actorDisplayName} assigned {entityKind} ownership to {targetLabel}.";

        var activity = new CrmSalesActivity
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            OpportunityId = opportunityId,
            LeadId = leadId,
            AccountId = accountId,
            CanonicalContactId = canonicalContactId,
            ActivityKind = SalesActivityKind.Note,
            Summary = summary,
            BodyText = body,
            MetadataJson = JsonSerializer.Serialize(
                new
                {
                    eventType = "ownership_transfer",
                    entityKind,
                    recordId,
                    previousOwnerId,
                    newOwnerId,
                    previousTeamId,
                    newTeamId,
                    actorUserId = callerUserId,
                    isCrossOwnerTakeover = isCrossOwner,
                    reason = trimmedReason,
                }
            ),
            ContainsPii = false,
            ActorUserId = callerUserId,
            ActorDisplaySnapshot = actorDisplayName,
            OccurredAtUtc = DateTime.UtcNow,
            IsActive = true,
        };

        await activityRepository.AddAsync(activity, ct);
    }

    /// <summary>
    /// Dispatches bilingual warning (to displaced owner) and info (to new owner) notifications
    /// after an ownership transfer has been committed.
    /// </summary>
    public static async Task DispatchOwnershipTransferNotificationsAsync(
        INotificationService? notificationService,
        Guid tenantId,
        string entityKind,
        string recordTitle,
        string actionUrl,
        string transferCorrelationId,
        Guid? previousOwnerId,
        Guid newOwnerId,
        Guid callerUserId,
        string actorDisplayName,
        string? newOwnerDisplayName,
        string? assignmentReason,
        CancellationToken ct
    )
    {
        if (notificationService is null)
            return;

        var trimmedReason = string.IsNullOrWhiteSpace(assignmentReason)
            ? null
            : assignmentReason.Trim();
        var entityLabelEn = entityKind.Equals("lead", StringComparison.OrdinalIgnoreCase)
            ? "lead"
            : "opportunity";
        var entityLabelAr = entityKind.Equals("lead", StringComparison.OrdinalIgnoreCase)
            ? "العميل المحتمل"
            : "الفرصة البيعية";
        var assigneeLabel = string.IsNullOrWhiteSpace(newOwnerDisplayName)
            ? "another team member"
            : newOwnerDisplayName;
        var assigneeLabelAr = string.IsNullOrWhiteSpace(newOwnerDisplayName)
            ? "عضو آخر في الفريق"
            : newOwnerDisplayName;
        // Omit raw manager assignment remarks from push payloads; the full reason remains
        // recorded solely inside the immutable CrmSalesActivity audit trail.
        var collectionRoute = entityKind.Equals("lead", StringComparison.OrdinalIgnoreCase)
            ? "/crm/leads"
            : "/crm/opportunities";

        // 1. Displaced previous owner receives a high-visibility Warning alert linked to collection root
        // (since they may no longer hold record access to the reassigned entity).
        if (IsCrossOwnerTakeover(previousOwnerId, newOwnerId, callerUserId))
        {
            var titleEn = $"Ownership Reassigned: {recordTitle}";
            var titleAr = $"تم نقل ملكية {entityLabelAr}: {recordTitle}";
            var bodyEn =
                $"{actorDisplayName} reassigned {entityLabelEn} \"{recordTitle}\" from you to {assigneeLabel}.";
            var bodyAr =
                $"قام {actorDisplayName} بنقل ملكية {entityLabelAr} \"{recordTitle}\" منك إلى {assigneeLabelAr}.";

            await notificationService.SendAsync(
                title: titleEn,
                body: bodyEn,
                type: NotificationType.Warning,
                target: NotificationTarget.User,
                userId: previousOwnerId!.Value,
                tenantId: tenantId,
                category: NotificationCategory.General,
                actionUrl: collectionRoute,
                ct: ct,
                idempotencyKey: $"crm:{entityKind}:transfer:{transferCorrelationId}:displaced",
                titleEn: titleEn,
                titleAr: titleAr,
                bodyEn: bodyEn,
                bodyAr: bodyAr
            );
        }

        // 2. New assignee (when not self-assigning and ownership actually changed) receives an Info alert
        if (newOwnerId != Guid.Empty && newOwnerId != callerUserId && newOwnerId != previousOwnerId)
        {
            var titleEn = $"Record Assigned to You: {recordTitle}";
            var titleAr = $"تم إسناد {entityLabelAr} إليك: {recordTitle}";
            var bodyEn = $"{actorDisplayName} assigned {entityLabelEn} \"{recordTitle}\" to you.";
            var bodyAr = $"قام {actorDisplayName} بإسناد {entityLabelAr} \"{recordTitle}\" إليك.";

            await notificationService.SendAsync(
                title: titleEn,
                body: bodyEn,
                type: NotificationType.Info,
                target: NotificationTarget.User,
                userId: newOwnerId,
                tenantId: tenantId,
                category: NotificationCategory.General,
                actionUrl: actionUrl,
                ct: ct,
                idempotencyKey: $"crm:{entityKind}:transfer:{transferCorrelationId}:assigned",
                titleEn: titleEn,
                titleAr: titleAr,
                bodyEn: bodyEn,
                bodyAr: bodyAr
            );
        }
    }
}
