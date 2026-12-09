using System.Linq.Expressions;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using CRM.Application.Abstractions;
using CRM.Application.Authorization;
using CRM.Application.DTOs;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;
using CRM.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CRM.Infrastructure.Services;

/// <summary>
/// Server-authoritative enforcement of Option D (D4/B-v2) Bound Grant record visibility
/// and Section 2B Mandatory Restricted Pipeline ACL gates.
/// <list type="bullet">
/// <item>Evaluates indivisible 8-tuple <see cref="BoundGrant"/> objects via <see cref="IBoundGrantEvaluator"/> in DNF.</item>
/// <item>Supports per-action <c>tenant_all</c>, <c>managed_teams</c>, <c>team</c>, <c>direct_reports</c>,
/// <c>reporting_tree</c>, <c>pipeline_all</c>, <c>unassigned</c>, and <c>own</c> scopes.</item>
/// <item>Enforces Section 2B Mandatory Restricted Pipeline gates even for <c>tenant_all</c> readers unless
/// explicit <c>CrmPipelineAccess</c> or <c>crm.pipelines.restricted.override</c> is held.</item>
/// <item>Enforces active <see cref="CrmRecordManagerGrant"/> records with strict <c>TargetEntityType</c> matching.</item>
/// </list>
/// </summary>
public sealed class CrmRecordVisibilityPolicy : ICrmRecordVisibilityPolicy
{
    private const string RestrictedPipelineOverridePermission = "crm.pipelines.restricted.override";
    private const string LeadsTriageUnassignedPermission = "crm.leads.triage_unassigned";

    private readonly CRMDbContext _dbContext;
    private readonly ICurrentUser? _currentUser;
    private readonly IBoundGrantEvaluator? _boundGrantEvaluator;
    private readonly ITeamMembershipReader? _teamMembershipReader;
    private readonly IStaffReader? _staffReader;

    public CrmRecordVisibilityPolicy(
        CRMDbContext dbContext,
        ICurrentUser? currentUser = null,
        IBoundGrantEvaluator? boundGrantEvaluator = null,
        ITeamMembershipReader? teamMembershipReader = null,
        IStaffReader? staffReader = null
    )
    {
        _dbContext = dbContext;
        _currentUser = currentUser;
        _boundGrantEvaluator = boundGrantEvaluator;
        _teamMembershipReader = teamMembershipReader;
        _staffReader = staffReader;
    }

    public Expression<Func<TEntity, bool>> BuildVisibilityPredicate<TEntity>(
        Guid tenantId,
        Guid callerUserId,
        IReadOnlyCollection<Guid> callerAssignedTeamIds,
        CrmActiveGrants activeGrants
    )
        where TEntity : class, ICrmScopedRecord
    {
        var teamIds = callerAssignedTeamIds.Concat(activeGrants.GrantedTeamIds).ToHashSet();
        var ownerIds = activeGrants.GrantedOwnerUserIds.ToHashSet();
        var recordIds = activeGrants.GrantedRecordIds.ToHashSet();
        var hasTenantAll = activeGrants.HasTenantAll;
        var canViewUnassigned = activeGrants.CanViewUnassigned;
        var restrictedPipelineIds =
            activeGrants.RestrictedPipelineIds?.ToHashSet() ?? new HashSet<Guid>();
        var accessiblePipelineIds =
            activeGrants.AccessiblePipelineIds?.ToHashSet() ?? new HashSet<Guid>();
        var managedPipelineIds =
            activeGrants.ManagedPipelineIds?.ToHashSet() ?? new HashSet<Guid>();
        var hasRestrictedOverride = activeGrants.HasRestrictedPipelineOverride;

        // Opportunity carries PipelineId and participates in Section 2B Mandatory Restricted Pipeline gates
        // as well as PipelineManager visibility.
        if (typeof(TEntity) == typeof(CrmOpportunity))
        {
            Expression<Func<CrmOpportunity, bool>> oppPredicate = r =>
                r.TenantId == tenantId
                && !r.IsDeleted
                // Section 2B Mandatory Restricted Resource Gate:
                // Even TenantAll cannot read records inside a Restricted pipeline without explicit pipeline access
                // or explicit crm.pipelines.restricted.override.
                && (
                    hasRestrictedOverride
                    || restrictedPipelineIds.Count == 0
                    || !restrictedPipelineIds.Contains(r.PipelineId)
                    || accessiblePipelineIds.Contains(r.PipelineId)
                )
                // Bound Grant DNF visibility disjunction:
                && (
                    hasTenantAll
                    || r.OwnerUserId == callerUserId
                    || (canViewUnassigned && r.OwnerUserId == null)
                    || (r.OwnerTeamId != null && teamIds.Contains(r.OwnerTeamId.Value))
                    || (r.OwnerUserId != null && ownerIds.Contains(r.OwnerUserId.Value))
                    || recordIds.Contains(r.Id)
                    || managedPipelineIds.Contains(r.PipelineId)
                );

            return (Expression<Func<TEntity, bool>>)(object)oppPredicate;
        }

        return r =>
            r.TenantId == tenantId
            && !r.IsDeleted
            && (
                hasTenantAll
                || r.OwnerUserId == callerUserId
                || (canViewUnassigned && r.OwnerUserId == null)
                || (r.OwnerTeamId != null && teamIds.Contains(r.OwnerTeamId.Value))
                || (r.OwnerUserId != null && ownerIds.Contains(r.OwnerUserId.Value))
                || recordIds.Contains(r.Id)
            );
    }

    public bool IsVisible<TEntity>(
        TEntity record,
        Guid tenantId,
        Guid callerUserId,
        IReadOnlyCollection<Guid> callerAssignedTeamIds,
        CrmActiveGrants activeGrants
    )
        where TEntity : class, ICrmScopedRecord
    {
        if (record.TenantId != tenantId || record.IsDeleted)
        {
            return false;
        }

        // Section 2B Mandatory Restricted Pipeline Gate (non-bypassable by TenantAll)
        if (record is CrmOpportunity opp)
        {
            var restricted = activeGrants.RestrictedPipelineIds;
            if (
                !activeGrants.HasRestrictedPipelineOverride
                && restricted is { Count: > 0 }
                && restricted.Contains(opp.PipelineId)
            )
            {
                var accessible = activeGrants.AccessiblePipelineIds;
                if (accessible is null || !accessible.Contains(opp.PipelineId))
                {
                    return false;
                }
            }
        }

        // 1. Authorized TenantAll bound grant (post-Section-2B gate)
        if (activeGrants.HasTenantAll)
        {
            return true;
        }

        // 2. Owner scope
        if (record.OwnerUserId.HasValue && record.OwnerUserId.Value == callerUserId)
        {
            return true;
        }

        // 3. Unassigned triage scope
        if (activeGrants.CanViewUnassigned && !record.OwnerUserId.HasValue)
        {
            return true;
        }

        // 4. Assigned Team scope, OrganizationCore TeamMembership, or Manager Team Grant
        if (record.OwnerTeamId.HasValue)
        {
            Guid teamId = record.OwnerTeamId.Value;
            if (
                callerAssignedTeamIds.Contains(teamId)
                || activeGrants.GrantedTeamIds.Contains(teamId)
            )
            {
                return true;
            }
        }

        // 5. Manager OwnerUser Grant or HRMS DirectReports / ReportingTree
        if (
            record.OwnerUserId.HasValue
            && activeGrants.GrantedOwnerUserIds.Contains(record.OwnerUserId.Value)
        )
        {
            return true;
        }

        // 6. Manager Individual Record Grant
        if (activeGrants.GrantedRecordIds.Contains(record.Id))
        {
            return true;
        }

        // 7. Pipeline Manager / PipelineAll visibility on Opportunities
        if (
            record is CrmOpportunity opportunity
            && activeGrants.ManagedPipelineIds is { Count: > 0 }
            && activeGrants.ManagedPipelineIds.Contains(opportunity.PipelineId)
        )
        {
            return true;
        }

        return false;
    }

    public async Task<CrmActiveGrants> ResolveActiveGrantsAsync(
        Guid tenantId,
        Guid callerUserId,
        DateTime utcNow,
        CrmGrantEntityType? targetEntityType = null,
        CancellationToken ct = default
    )
    {
        var teamIds = new HashSet<Guid>();
        var ownerIds = new HashSet<Guid>();
        var recordIds = new HashSet<Guid>();
        var hasTenantAll = false;
        var canViewUnassigned = false;
        var hasPipelineAll = false;
        var hasRestrictedOverride = false;
        var effectiveScope = RecordScopeNames.Own;
        var provenanceParts = new List<string>();

        // 1. Load active explicit CrmRecordManagerGrant rows (honoring TargetEntityType across all grant kinds)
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
            // Enforce TargetEntityType whenever the grant specifies one (fixes cross-entity grant leakage).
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

        // 2. Evaluate Option D indivisible Bound Grants for (actionCode, tenantId)
        var callerTeamIds = new HashSet<Guid>();
        if (
            _currentUser is not null
            && _currentUser.IsAuthenticated
            && _currentUser.Id == callerUserId
        )
        {
            var actionCodes = ResolveReadActionCodes(targetEntityType);
            var evaluator = _boundGrantEvaluator ?? new BoundGrantEvaluator();
            var ceiling = _currentUser.IsMembershipContext
                ? new GrantCeiling(
                    ConfinedTenantId: tenantId,
                    IsMembershipMode: true
                )
                : null;

            // System Protected Admin has explicit platform-governed full visibility (still subject to Section 2B check below).
            if (_currentUser.IsSystemProtectedAdmin)
            {
                hasTenantAll = true;
                canViewUnassigned = true;
                hasRestrictedOverride = true;
                effectiveScope = RecordScopeNames.TenantAll;
                provenanceParts.Add("System Protected Admin");
            }
            else
            {
                var rawGrants = _currentUser.BoundGrants;
                var resolvedScopes = new HashSet<RecordScopeKind>();

                // Evaluate each relevant action code strictly against targetTenantId (Theorem 1: Non-Escalation)
                foreach (var actionCode in actionCodes)
                {
                    var effective = evaluator.Evaluate(
                        rawGrants,
                        actionCode,
                        tenantId,
                        ceiling: ceiling,
                        utcNow: utcNow
                    );

                    foreach (var grant in effective.Grants)
                    {
                        resolvedScopes.Add(grant.RecordScope);
                        if (!string.IsNullOrWhiteSpace(grant.Provenance.SourceLabel))
                        {
                            provenanceParts.Add(
                                $"{grant.Provenance.SourceLabel} ({RecordScopeNames.ToCanonicalString(grant.RecordScope)})"
                            );
                        }
                    }

                    // Backward compatibility: if the caller holds the permission in this tenant without
                    // explicit BoundGrants populated (e.g., direct PermissionRecordScopes or SuperAdmin),
                    // apply tenant OWD default or SuperAdmin TenantAll strictly within active tenant.
                    if (!effective.HasAnyGrant && _currentUser.HasPermission(actionCode))
                    {
                        if (
                            _currentUser.PermissionRecordScopes.TryGetValue(
                                actionCode,
                                out var rawScope
                            ) && RecordScopeNames.TryParse(rawScope, out var parsedScope)
                        )
                        {
                            resolvedScopes.Add(parsedScope);
                        }
                        else if (_currentUser.IsSuperAdmin)
                        {
                            resolvedScopes.Add(RecordScopeKind.TenantAll);
                            provenanceParts.Add("Super Admin (tenant_all)");
                        }
                        else
                        {
                            var owdScope = await ResolveTenantOwdDefaultScopeAsync(
                                tenantId,
                                targetEntityType,
                                ct
                            );
                            resolvedScopes.Add(owdScope);
                            provenanceParts.Add(
                                $"Organization Default ({RecordScopeNames.ToCanonicalString(owdScope)})"
                            );
                        }
                    }
                }

                // Check dedicated unassigned-lead triage permission (valid for this tenant)
                var triageEval = evaluator.Evaluate(
                    rawGrants,
                    LeadsTriageUnassignedPermission,
                    tenantId,
                    ceiling: ceiling,
                    utcNow: utcNow
                );
                if (triageEval.HasAnyGrant || _currentUser.HasPermission(LeadsTriageUnassignedPermission))
                {
                    canViewUnassigned = true;
                }

                // Check explicit restricted-pipeline override permission (valid for this tenant)
                var overrideEval = evaluator.Evaluate(
                    rawGrants,
                    RestrictedPipelineOverridePermission,
                    tenantId,
                    ceiling: ceiling,
                    utcNow: utcNow
                );
                if (
                    overrideEval.HasAnyGrant
                    || _currentUser.HasPermission(RestrictedPipelineOverridePermission)
                )
                {
                    hasRestrictedOverride = true;
                }

                // Hydrate OrganizationCore team memberships when needed
                var needsTeamMembership =
                    resolvedScopes.Contains(RecordScopeKind.Team)
                    || resolvedScopes.Contains(RecordScopeKind.ManagedTeams)
                    || resolvedScopes.Contains(RecordScopeKind.PipelineAll);

                if (needsTeamMembership && _teamMembershipReader is not null)
                {
                    var memberTeams = await _teamMembershipReader.GetMemberTeamIdsAsync(
                        tenantId,
                        callerUserId,
                        ct
                    );
                    foreach (var tid in memberTeams)
                    {
                        callerTeamIds.Add(tid);
                    }
                }

                if (resolvedScopes.Contains(RecordScopeKind.TenantAll))
                {
                    hasTenantAll = true;
                    canViewUnassigned = true;
                }

                if (resolvedScopes.Contains(RecordScopeKind.Unassigned))
                {
                    canViewUnassigned = true;
                }

                if (resolvedScopes.Contains(RecordScopeKind.Team))
                {
                    foreach (var tid in callerTeamIds)
                    {
                        teamIds.Add(tid);
                    }
                }

                if (
                    resolvedScopes.Contains(RecordScopeKind.ManagedTeams)
                    && _teamMembershipReader is not null
                )
                {
                    var managedTeams = await _teamMembershipReader.GetLedTeamIdsAsync(
                        tenantId,
                        callerUserId,
                        ct
                    );
                    foreach (var tid in managedTeams)
                    {
                        teamIds.Add(tid);
                    }
                }

                if (
                    resolvedScopes.Contains(RecordScopeKind.DirectReports)
                    && _staffReader is not null
                )
                {
                    var reports = await _staffReader.GetSubordinateUserIdsAsync(
                        tenantId,
                        callerUserId,
                        maxDepth: 1,
                        ct: ct
                    );
                    foreach (var uid in reports)
                    {
                        ownerIds.Add(uid);
                    }
                }

                if (
                    resolvedScopes.Contains(RecordScopeKind.ReportingTree)
                    && _staffReader is not null
                )
                {
                    var subtree = await _staffReader.GetSubordinateUserIdsAsync(
                        tenantId,
                        callerUserId,
                        maxDepth: 10,
                        ct: ct
                    );
                    foreach (var uid in subtree)
                    {
                        ownerIds.Add(uid);
                    }
                }

                if (resolvedScopes.Contains(RecordScopeKind.PipelineAll))
                {
                    hasPipelineAll = true;
                }

                effectiveScope = SelectSummaryScopeLabel(
                    resolvedScopes,
                    teamIds.Count > 0 || ownerIds.Count > 0 || recordIds.Count > 0
                );
            }
        }
        else if (teamIds.Count > 0 || ownerIds.Count > 0)
        {
            effectiveScope = RecordScopeNames.ManagedTeams;
        }

        // 3. Load Section 2B Mandatory Restricted Pipelines & active CrmPipelineAccess ACLs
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

        // Ensure team IDs are available for team-based pipeline ACL entries when restricted pipelines exist
        if (
            callerTeamIds.Count == 0
            && _teamMembershipReader is not null
            && (restrictedPipelineIds.Count > 0 || hasPipelineAll)
        )
        {
            var memberTeams = await _teamMembershipReader.GetMemberTeamIdsAsync(
                tenantId,
                callerUserId,
                ct
            );
            foreach (var tid in memberTeams)
            {
                callerTeamIds.Add(tid);
            }
        }

        var teamIdsForAcl = callerTeamIds.Concat(teamIds).ToHashSet();
        var aclEntries = await _dbContext
            .PipelineAccessEntries.Where(a =>
                a.TenantId == tenantId
                && !a.IsDeleted
                && a.RevokedAtUtc == null
                && (a.ExpiresAtUtc == null || a.ExpiresAtUtc > utcNow)
                && a.AccessLevel >= CrmPipelineAccessLevel.Viewer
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
            if (entry.AccessLevel >= CrmPipelineAccessLevel.Manager || hasPipelineAll)
            {
                managedPipelineIds.Add(entry.PipelineId);
            }
        }

        if (managedPipelineIds.Count > 0 && effectiveScope == RecordScopeNames.Own)
        {
            effectiveScope = RecordScopeNames.PipelineAll;
            provenanceParts.Add("Pipeline Manager ACL");
        }

        var provenanceLabel =
            provenanceParts.Count > 0 ? string.Join(" · ", provenanceParts.Distinct()) : null;

        return new CrmActiveGrants(
            teamIds,
            ownerIds,
            recordIds,
            HasTenantAll: hasTenantAll,
            CanViewUnassigned: canViewUnassigned,
            RestrictedPipelineIds: restrictedPipelineIds,
            AccessiblePipelineIds: accessiblePipelineIds,
            ManagedPipelineIds: managedPipelineIds,
            HasRestrictedPipelineOverride: hasRestrictedOverride,
            EffectiveScope: effectiveScope,
            ProvenanceLabel: provenanceLabel
        );
    }

    public async Task<bool> CanViewRecordAsync<TEntity>(
        TEntity record,
        Guid tenantId,
        Guid callerUserId,
        IReadOnlyCollection<Guid> callerAssignedTeamIds,
        DateTime utcNow,
        CrmGrantEntityType? targetEntityType = null,
        CancellationToken ct = default
    )
        where TEntity : class, ICrmScopedRecord
    {
        var grants = await ResolveActiveGrantsAsync(
            tenantId,
            callerUserId,
            utcNow,
            targetEntityType,
            ct
        );
        return IsVisible(record, tenantId, callerUserId, callerAssignedTeamIds, grants);
    }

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
            entityScopes["activity"] = grants.EffectiveScope;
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
            _ => settings.OpportunityVisibilityDefault,
        };

        return RecordScopeNames.TryParse(raw, out var parsed) && parsed != RecordScopeKind.None
            ? parsed
            : RecordScopeKind.Own;
    }

    private static string[] ResolveReadActionCodes(CrmGrantEntityType? targetEntityType) =>
        targetEntityType switch
        {
            CrmGrantEntityType.Lead => ["crm.leads.read", "crm.leads.view"],
            CrmGrantEntityType.Opportunity => ["crm.opportunities.read", "crm.opportunities.view"],
            CrmGrantEntityType.Account => ["crm.accounts.read", "crm.accounts.view"],
            CrmGrantEntityType.Contact => ["crm.contacts.read", "crm.contacts.view"],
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
}
