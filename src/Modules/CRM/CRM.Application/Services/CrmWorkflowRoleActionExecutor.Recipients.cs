using Core.Application.Abstractions;
using Core.Application.Abstractions.Crm;
using CRM.Domain.Interfaces;

namespace CRM.Application.Services;

/// <summary>
/// Recipient resolution helpers for <see cref="CrmWorkflowRoleActionExecutor"/>.
/// </summary>
public static partial class CrmWorkflowRoleActionExecutor
{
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

        var bare =
            targetRoleKey.StartsWith("pipe_role:", StringComparison.OrdinalIgnoreCase)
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

        if (matchedRole.MemberTeamIds is { Count: > 0 } && teamMembershipReader is not null)
        {
            foreach (var teamId in matchedRole.MemberTeamIds)
            {
                if (teamId == Guid.Empty)
                {
                    continue;
                }

                var members = await teamMembershipReader.GetTeamMemberAdminIdsAsync(
                    tenantId,
                    teamId,
                    ct
                );
                foreach (var memberId in members)
                {
                    resolved.Add(memberId);
                }
            }
        }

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
                        || string.Equals(
                            c.DisplayName,
                            rawMember,
                            StringComparison.OrdinalIgnoreCase
                        )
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
