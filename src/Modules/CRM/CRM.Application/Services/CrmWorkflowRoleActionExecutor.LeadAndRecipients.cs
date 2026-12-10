using System.Text.Json;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Crm;
using Core.Domain.Enums;
using CRM.Application.DTOs.Workflows;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;

namespace CRM.Application.Services;

/// <summary>
/// Lead handoff execution and role recipient resolution helpers for <see cref="CrmWorkflowRoleActionExecutor"/>.
/// </summary>
public static partial class CrmWorkflowRoleActionExecutor
{
    public static async Task ExecuteLeadRoleActionAsync(
        CrmLead lead,
        CrmPipelineStage? targetStage,
        WorkflowTransitionSpec? matchedTransition,
        WorkflowRuleSpec? rule,
        Guid tenantId,
        Guid callerUserId,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        ICrmSalesActivityRepository? activityRepository,
        ICrmSettingsRepository? settingsRepository,
        IStaffReader? staffReader,
        ITeamMembershipReader? teamMembershipReader,
        ICrmTenantUserLookupReader? tenantUserLookupReader,
        INotificationService? notificationService,
        CancellationToken ct
    )
    {
        if (rule?.Parameters is null)
        {
            return;
        }

        var targetRoleKey = ResolveParam(rule.Parameters, "targetRoleKey", "roleKey", "roles");
        if (string.IsNullOrWhiteSpace(targetRoleKey))
        {
            return;
        }

        var stageKey = targetStage?.StageKey ?? lead.StageKey ?? "updated";
        var stageLabelEn = targetStage?.LabelEn ?? stageKey;
        var stageLabelAr = targetStage?.LabelAr ?? stageLabelEn;
        var actionTitle =
            ResolveParam(rule.Parameters, "actionTitle", "taskSubject")
            ?? $"Action required for lead stage {stageLabelEn}";
        var dueInDays = ResolveParam(rule.Parameters, "dueInDays") ?? "2";
        var reassignOwner = string.Equals(
            ResolveParam(rule.Parameters, "reassignOwner"),
            "true",
            StringComparison.OrdinalIgnoreCase
        );

        var recipientIds = await ResolveRecipientUserIdsAsync(
            targetRoleKey.Trim(),
            tenantId,
            lead.OwnerUserId,
            lead.OwnerTeamId,
            settingsRepository,
            staffReader,
            teamMembershipReader,
            tenantUserLookupReader,
            idEncryption,
            ct
        );

        if (activityRepository is not null)
        {
            var activity = new CrmSalesActivity
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                LeadId = lead.Id,
                OpportunityId = lead.ConvertedOpportunityId,
                AccountId = lead.AccountId,
                PartyId = lead.VerifiedPartyId ?? lead.OrganizationPartyId ?? lead.PersonPartyId,
                ActivityKind = SalesActivityKind.FollowUpLinked,
                Summary = actionTitle,
                BodyText =
                    $"Workflow stage handoff assigned to '{targetRoleKey.Trim()}' for stage '{stageLabelEn}' (Due in {dueInDays} days).",
                MetadataJson = JsonSerializer.Serialize(
                    new
                    {
                        autoCreatedByWorkflow = true,
                        actionType = "assign_role_action",
                        assignedRoleKey = targetRoleKey.Trim(),
                        assignedUserIds = recipientIds,
                        dueInDays,
                        targetStageKey = stageKey,
                        transitionId = matchedTransition?.Id,
                        reassignOwner,
                    }
                ),
                ContainsPii = false,
                ActorUserId = callerUserId,
                ActorDisplaySnapshot = currentUser.Username ?? "CRM Workflow Engine",
                OccurredAtUtc = DateTime.UtcNow,
                IsActive = true,
            };
            await activityRepository.AddAsync(activity, ct);
        }

        var encryptedLeadId = idEncryption.Encrypt(lead.Id);
        var actionUrl = $"/crm/leads/{encryptedLeadId}";
        var actorDisplay = currentUser.Username ?? "CRM Workflow Engine";
        var leadLabel = string.IsNullOrWhiteSpace(lead.Title) ? "Lead" : lead.Title;

        if (notificationService is not null && recipientIds.Count > 0)
        {
            foreach (var recipientId in recipientIds)
            {
                if (recipientId == Guid.Empty)
                {
                    continue;
                }

                await notificationService.SendAsync(
                    title: $"Action Required: {leadLabel}",
                    body: $"{actionTitle} — lead stage {stageLabelEn} requires attention from {targetRoleKey.Trim()}.",
                    type: NotificationType.Info,
                    target: NotificationTarget.User,
                    userId: recipientId,
                    tenantId: tenantId,
                    category: NotificationCategory.General,
                    actionUrl: actionUrl,
                    ct: ct,
                    idempotencyKey: $"crm:lead:roleaction:{lead.Id:N}:{stageKey}:{recipientId:N}",
                    titleEn: $"Action Required: {leadLabel}",
                    titleAr: $"إجراء مطلوب: {leadLabel}",
                    bodyEn: $"{actionTitle} — lead stage {stageLabelEn} requires attention from {targetRoleKey.Trim()}.",
                    bodyAr: $"{actionTitle} — تتطلب مرحلة العميل المحتمل {stageLabelAr} إجراءً من الدور {targetRoleKey.Trim()}."
                );
            }
        }

        if (reassignOwner && recipientIds.Count == 1 && recipientIds[0] != Guid.Empty)
        {
            var newOwnerId = recipientIds[0];
            var previousOwnerId = lead.OwnerUserId;
            if (previousOwnerId != newOwnerId)
            {
                var handoffReason =
                    $"Workflow role handoff ({targetRoleKey.Trim()}) on lead stage transition to {stageLabelEn}";
                lead.OwnerUserId = newOwnerId;
                lead.AdvanceRowVersion();

                await CrmOwnershipTransferGovernanceService.RecordOwnershipAuditActivityAsync(
                    activityRepository,
                    tenantId,
                    "lead",
                    lead.Id,
                    lead.ConvertedOpportunityId,
                    lead.Id,
                    lead.AccountId,
                    lead.VerifiedPartyId ?? lead.OrganizationPartyId ?? lead.PersonPartyId,
                    previousOwnerId,
                    newOwnerId,
                    lead.OwnerTeamId,
                    lead.OwnerTeamId,
                    callerUserId,
                    actorDisplay,
                    null,
                    handoffReason,
                    ct
                );

                await CrmOwnershipTransferGovernanceService.DispatchOwnershipTransferNotificationsAsync(
                    notificationService,
                    tenantId,
                    "lead",
                    leadLabel,
                    actionUrl,
                    $"wf-{lead.Id:N}-{stageKey}",
                    previousOwnerId,
                    newOwnerId,
                    callerUserId,
                    actorDisplay,
                    null,
                    handoffReason,
                    ct
                );
            }
        }
    }

    public static async Task<IReadOnlyList<Guid>> ResolveRecipientUserIdsAsync(
        string targetRoleKey,
        Guid tenantId,
        Guid? ownerUserId,
        Guid? ownerTeamId,
        ICrmSettingsRepository? settingsRepository,
        IStaffReader? staffReader,
        ITeamMembershipReader? teamMembershipReader,
        ICrmTenantUserLookupReader? tenantUserLookupReader,
        IIdEncryptionService idEncryption,
        CancellationToken ct
    )
    {
        if (
            string.Equals(
                targetRoleKey,
                "principal:record.owner_manager",
                StringComparison.OrdinalIgnoreCase
            )
            && ownerUserId.HasValue
            && ownerUserId.Value != Guid.Empty
            && staffReader is not null
        )
        {
            var mgrId = await staffReader.GetManagerUserIdForUserAsync(
                tenantId,
                ownerUserId.Value,
                ct
            );
            return mgrId.HasValue && mgrId.Value != Guid.Empty ? [mgrId.Value] : [];
        }

        if (
            string.Equals(
                targetRoleKey,
                "principal:record.team_lead",
                StringComparison.OrdinalIgnoreCase
            )
            && ownerTeamId.HasValue
            && ownerTeamId.Value != Guid.Empty
            && teamMembershipReader is not null
        )
        {
            var leadId = await teamMembershipReader.GetTeamLeadAdminIdAsync(
                tenantId,
                ownerTeamId.Value,
                ct
            );
            return leadId.HasValue && leadId.Value != Guid.Empty ? [leadId.Value] : [];
        }

        if (settingsRepository is null || tenantId == Guid.Empty)
        {
            return [];
        }

        var settings = await settingsRepository.GetOrCreateTenantSettingsAsync(tenantId, ct);
        var roles = CrmWorkflowPrincipalResolver.ParseConfiguredRoles(
            settings?.CustomFieldsConfigJson,
            idEncryption
        );

        var bare = targetRoleKey.StartsWith("pipe_role:", StringComparison.OrdinalIgnoreCase)
            ? targetRoleKey.Substring("pipe_role:".Length)
            : targetRoleKey.StartsWith("role:", StringComparison.OrdinalIgnoreCase)
                ? targetRoleKey.Substring("role:".Length)
                : targetRoleKey;

        var matchedRole = roles.FirstOrDefault(r =>
            string.Equals(r.Key, targetRoleKey, StringComparison.OrdinalIgnoreCase)
            || string.Equals(r.Key, $"pipe_role:{bare}", StringComparison.OrdinalIgnoreCase)
            || string.Equals(r.Key, $"role:{bare}", StringComparison.OrdinalIgnoreCase)
        );
        if (matchedRole is null)
        {
            return [];
        }

        var resolved = new HashSet<Guid>(matchedRole.MemberUserIds);

        if (matchedRole.MemberNames.Count > 0 && tenantUserLookupReader is not null)
        {
            foreach (var rawMember in matchedRole.MemberNames)
            {
                if (Guid.TryParse(rawMember, out var parsedId) && parsedId != Guid.Empty)
                {
                    resolved.Add(parsedId);
                    continue;
                }

                var decrypted = idEncryption.TryDecrypt(rawMember);
                if (decrypted.HasValue && decrypted.Value != Guid.Empty)
                {
                    resolved.Add(decrypted.Value);
                    continue;
                }

                var candidates = await tenantUserLookupReader.SearchActiveUsersAsync(
                    tenantId,
                    rawMember,
                    5,
                    ct
                );
                foreach (var c in candidates)
                {
                    if (
                        string.Equals(c.Email, rawMember, StringComparison.OrdinalIgnoreCase)
                        || string.Equals(c.DisplayName, rawMember, StringComparison.OrdinalIgnoreCase)
                    )
                    {
                        resolved.Add(c.Id);
                    }
                }
            }
        }

        return resolved.Where(g => g != Guid.Empty).ToList();
    }

    private static string? ResolveParam(
        IReadOnlyDictionary<string, string> parameters,
        params string[] keys
    )
    {
        foreach (var k in keys)
        {
            if (parameters.TryGetValue(k, out var val) && !string.IsNullOrWhiteSpace(val))
            {
                return val.Trim();
            }
        }

        return null;
    }
}
