using Core.Application.Authorization;
using CRM.Application.DTOs;
using CRM.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace CRM.Infrastructure.Services;

/// <summary>
/// Manager grant loading, Section 2B restricted pipeline ACL resolution, and caller access-scope
/// summary projection for <see cref="CrmRecordVisibilityPolicy"/>.
/// </summary>
public sealed partial class CrmRecordVisibilityPolicy
{
    public async Task<CrmAccessScopeSummaryDto> ResolveAccessScopeSummaryAsync(
        Guid tenantId,
        Guid callerUserId,
        DateTime utcNow,
        CrmGrantEntityType? targetEntityType = null,
        CancellationToken ct = default
    )
    {
        var grants = await ResolveActiveGrantsAsync(
            tenantId,
            callerUserId,
            utcNow,
            targetEntityType,
            ct
        );

        var entityScopes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (!targetEntityType.HasValue)
        {
            foreach (
                var kind in new[]
                {
                    CrmGrantEntityType.Lead,
                    CrmGrantEntityType.Opportunity,
                    CrmGrantEntityType.Account,
                    CrmGrantEntityType.Contact,
                }
            )
            {
                var perEntity = await ResolveActiveGrantsAsync(
                    tenantId,
                    callerUserId,
                    utcNow,
                    kind,
                    ct
                );
                entityScopes[kind.ToString().ToLowerInvariant()] = perEntity.EffectiveScope;
            }

            var activityOwdRaw = await _dbContext
                .TenantSettings.Where(s => s.TenantId == tenantId && !s.IsDeleted)
                .AsNoTracking()
                .Select(s => s.ActivityVisibilityDefault)
                .FirstOrDefaultAsync(ct);

            if (
                string.Equals(
                    activityOwdRaw,
                    "parent_inherited",
                    StringComparison.OrdinalIgnoreCase
                )
            )
            {
                entityScopes["activity"] = "parent_inherited";
            }
            else
            {
                var activityGrants = await ResolveActiveGrantsAsync(
                    tenantId,
                    callerUserId,
                    utcNow,
                    CrmGrantEntityType.Activity,
                    ct
                );
                entityScopes["activity"] = activityGrants.EffectiveScope;
            }
        }

        var isBroaderThanOwn =
            grants.HasTenantAll
            || grants.GrantedTeamIds.Count > 0
            || grants.GrantedOwnerUserIds.Count > 0
            || (grants.ManagedPipelineIds?.Count ?? 0) > 0
            || !string.Equals(
                grants.EffectiveScope,
                RecordScopeNames.Own,
                StringComparison.OrdinalIgnoreCase
            );

        var canFilterByTeam =
            grants.HasTenantAll
            || grants.GrantedTeamIds.Count > 0
            || (grants.ManagedPipelineIds?.Count ?? 0) > 0
            || string.Equals(
                grants.EffectiveScope,
                RecordScopeNames.Team,
                StringComparison.OrdinalIgnoreCase
            )
            || string.Equals(
                grants.EffectiveScope,
                RecordScopeNames.ManagedTeams,
                StringComparison.OrdinalIgnoreCase
            );

        return new CrmAccessScopeSummaryDto(
            EffectiveScope: grants.EffectiveScope,
            ProvenanceLabel: grants.ProvenanceLabel,
            HasRestrictedPipelines: (grants.RestrictedPipelineIds?.Count ?? 0) > 0,
            CanFilterByOwner: isBroaderThanOwn,
            CanFilterByTeam: canFilterByTeam,
            CanViewUnassigned: grants.CanViewUnassigned,
            EntityScopes: entityScopes.Count > 0 ? entityScopes : null
        );
    }

    private async Task LoadManagerGrantsAsync(
        Guid tenantId,
        Guid callerUserId,
        DateTime utcNow,
        bool isWriteAction,
        CrmGrantEntityType? targetEntityType,
        HashSet<Guid> teamIds,
        HashSet<Guid> ownerIds,
        HashSet<Guid> recordIds,
        CancellationToken ct
    )
    {
        // CrmRecordManagerGrant authorizes delegated oversight visibility only; write/assign actions
        // remain strictly governed by explicit write BoundGrants.
        if (isWriteAction)
        {
            return;
        }
        var managerGrants = await _dbContext
            .RecordManagerGrants.Where(g =>
                g.TenantId == tenantId
                && !g.IsDeleted
                && g.ManagerUserId == callerUserId
                && g.RevokedAtUtc == null
                && (g.ExpiresAtUtc == null || g.ExpiresAtUtc > utcNow)
            )
            .AsNoTracking()
            .ToListAsync(ct);

        foreach (var g in managerGrants)
        {
            if (
                targetEntityType.HasValue
                && g.TargetEntityType.HasValue
                && g.TargetEntityType.Value != targetEntityType.Value
            )
            {
                continue;
            }

            switch (g.ScopeKind)
            {
                case ManagerGrantScopeKind.Team when g.TargetTeamId.HasValue:
                    teamIds.Add(g.TargetTeamId.Value);
                    break;
                case ManagerGrantScopeKind.OwnerUser when g.TargetOwnerUserId.HasValue:
                    ownerIds.Add(g.TargetOwnerUserId.Value);
                    break;
                case ManagerGrantScopeKind.Record when g.TargetEntityId.HasValue:
                    recordIds.Add(g.TargetEntityId.Value);
                    break;
            }
        }
    }

    private async Task<(
        HashSet<Guid> RestrictedPipelineIds,
        HashSet<Guid> AccessiblePipelineIds,
        HashSet<Guid> ManagedPipelineIds
    )> LoadPipelineAccessGrantsAsync(
        Guid tenantId,
        Guid callerUserId,
        DateTime utcNow,
        HashSet<Guid> callerTeamIds,
        HashSet<Guid> teamIds,
        bool hasPipelineAll,
        bool isWriteAction,
        CancellationToken ct
    )
    {
        var restrictedPipelineIds = new HashSet<Guid>(
            await _dbContext
                .Pipelines.AsNoTracking()
                .Where(p =>
                    p.TenantId == tenantId
                    && !p.IsDeleted
                    && p.AccessMode == CrmPipelineAccessMode.Restricted
                )
                .Select(p => p.Id)
                .ToListAsync(ct)
        );

        var accessiblePipelineIds = new HashSet<Guid>();
        var managedPipelineIds = new HashSet<Guid>();

        if (
            callerTeamIds.Count == 0
            && _teamMembershipReader is not null
            && (restrictedPipelineIds.Count > 0 || hasPipelineAll)
        )
        {
            foreach (
                var tid in await _teamMembershipReader.GetMemberTeamIdsAsync(
                    tenantId,
                    callerUserId,
                    ct
                )
            )
            {
                callerTeamIds.Add(tid);
            }
        }

        var requiredAccessLevel = isWriteAction
            ? CrmPipelineAccessLevel.Participant
            : CrmPipelineAccessLevel.Viewer;

        var teamIdsForAcl = callerTeamIds.Concat(teamIds).ToHashSet();
        var aclEntries = await _dbContext
            .PipelineAccessEntries.Where(a =>
                a.TenantId == tenantId
                && !a.IsDeleted
                && a.RevokedAtUtc == null
                && (a.ExpiresAtUtc == null || a.ExpiresAtUtc > utcNow)
                && a.AccessLevel >= requiredAccessLevel
                && (
                    (a.PrincipalKind == "User" && a.PrincipalId == callerUserId)
                    || (a.PrincipalKind == "Team" && teamIdsForAcl.Contains(a.PrincipalId))
                )
            )
            .AsNoTracking()
            .ToListAsync(ct);

        foreach (var entry in aclEntries)
        {
            accessiblePipelineIds.Add(entry.PipelineId);
            if (entry.AccessLevel >= CrmPipelineAccessLevel.Manager)
            {
                managedPipelineIds.Add(entry.PipelineId);
            }
        }

        return (restrictedPipelineIds, accessiblePipelineIds, managedPipelineIds);
    }

    private static string[] ResolveReadActionCodes(CrmGrantEntityType? targetEntityType) =>
        targetEntityType switch
        {
            CrmGrantEntityType.Lead => ["crm.leads.read", "crm.leads.view"],
            CrmGrantEntityType.Opportunity => ["crm.opportunities.read", "crm.opportunities.view"],
            CrmGrantEntityType.Account => ["crm.accounts.read", "crm.accounts.view"],
            CrmGrantEntityType.Contact => ["crm.contacts.read", "crm.contacts.view"],
            CrmGrantEntityType.Activity => ["crm.activities.read", "crm.activities.view"],
            _ =>
            [
                "crm.opportunities.read",
                "crm.leads.read",
                "crm.accounts.read",
                "crm.contacts.read",
                "crm.activities.read",
            ],
        };

    private static string SelectSummaryScopeLabel(
        IReadOnlySet<RecordScopeKind> resolvedScopes,
        bool hasExplicitManagerGrants
    )
    {
        if (resolvedScopes.Contains(RecordScopeKind.TenantAll))
            return RecordScopeNames.TenantAll;
        if (resolvedScopes.Contains(RecordScopeKind.PipelineAll))
            return RecordScopeNames.PipelineAll;
        if (resolvedScopes.Contains(RecordScopeKind.ReportingTree))
            return RecordScopeNames.ReportingTree;
        if (resolvedScopes.Contains(RecordScopeKind.ManagedTeams) || hasExplicitManagerGrants)
            return RecordScopeNames.ManagedTeams;
        if (resolvedScopes.Contains(RecordScopeKind.DirectReports))
            return RecordScopeNames.DirectReports;
        if (resolvedScopes.Contains(RecordScopeKind.Department))
            return RecordScopeNames.Department;
        if (resolvedScopes.Contains(RecordScopeKind.Branch))
            return RecordScopeNames.Branch;
        if (resolvedScopes.Contains(RecordScopeKind.Team))
            return RecordScopeNames.Team;
        if (resolvedScopes.Contains(RecordScopeKind.Unassigned))
            return RecordScopeNames.Unassigned;
        return RecordScopeNames.Own;
    }

    private async Task<RecordScopeKind> ResolveTenantOwdDefaultScopeAsync(
        Guid tenantId,
        CrmGrantEntityType? targetEntityType,
        CancellationToken ct
    )
    {
        var settings = await _dbContext
            .TenantSettings.Where(s => s.TenantId == tenantId && !s.IsDeleted)
            .AsNoTracking()
            .FirstOrDefaultAsync(ct);

        if (settings is null)
        {
            return RecordScopeKind.Own;
        }

        var raw = targetEntityType switch
        {
            CrmGrantEntityType.Lead => settings.LeadVisibilityDefault,
            CrmGrantEntityType.Opportunity => settings.OpportunityVisibilityDefault,
            CrmGrantEntityType.Account => settings.AccountVisibilityDefault,
            CrmGrantEntityType.Contact => settings.ContactVisibilityDefault,
            CrmGrantEntityType.Activity => settings.ActivityVisibilityDefault,
            _ => settings.OpportunityVisibilityDefault,
        };

        return RecordScopeNames.TryParse(raw, out var parsed) && parsed != RecordScopeKind.None
            ? parsed
            : RecordScopeKind.Own;
    }
}
