using System.Linq.Expressions;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using CRM.Application.Abstractions;
using CRM.Application.Authorization;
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
public sealed partial class CrmRecordVisibilityPolicy
    : ICrmRecordVisibilityPolicy,
        ICrmRecordActionPolicy,
        IDisposable
{
    private const string RestrictedPipelineOverridePermission = "crm.pipelines.restricted.override";
    private const string LeadsTriageUnassignedPermission = "crm.leads.triage_unassigned";

    private readonly CRMDbContext _dbContext;
    private readonly ICurrentUser? _currentUser;
    private readonly IBoundGrantEvaluator? _boundGrantEvaluator;
    private readonly ITeamMembershipReader? _teamMembershipReader;
    private readonly IStaffReader? _staffReader;
    private readonly IDataScopeService? _dataScopeService;

    public CrmRecordVisibilityPolicy(
        CRMDbContext dbContext,
        ICurrentUser? currentUser = null,
        IBoundGrantEvaluator? boundGrantEvaluator = null,
        ITeamMembershipReader? teamMembershipReader = null,
        IStaffReader? staffReader = null,
        IDataScopeService? dataScopeService = null
    )
    {
        _dbContext = dbContext;
        _currentUser = currentUser;
        _boundGrantEvaluator = boundGrantEvaluator;
        _teamMembershipReader = teamMembershipReader;
        _staffReader = staffReader;
        _dataScopeService = dataScopeService;

        if (_dbContext is not null)
        {
            _dbContext.SavedChanges += OnDbContextSavedChanges;
        }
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
        var restrictedPipelineIds = activeGrants.RestrictedPipelineIds?.ToHashSet()
            ?? new HashSet<Guid>();
        var accessiblePipelineIds = activeGrants.AccessiblePipelineIds?.ToHashSet()
            ?? new HashSet<Guid>();
        var managedPipelineIds = activeGrants.ManagedPipelineIds?.ToHashSet()
            ?? new HashSet<Guid>();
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

        if (typeof(TEntity) == typeof(CrmLead))
        {
            Expression<Func<CrmLead, bool>> leadPredicate = r =>
                r.TenantId == tenantId
                && !r.IsDeleted
                // Section 2B Mandatory Restricted Resource Gate:
                // Leads assigned to a Restricted pipeline respect pipeline ACLs and override privileges.
                && (
                    hasRestrictedOverride
                    || restrictedPipelineIds.Count == 0
                    || !r.PipelineId.HasValue
                    || !restrictedPipelineIds.Contains(r.PipelineId.Value)
                    || accessiblePipelineIds.Contains(r.PipelineId.Value)
                )
                // Bound Grant DNF visibility disjunction:
                && (
                    hasTenantAll
                    || r.OwnerUserId == callerUserId
                    || (canViewUnassigned && r.OwnerUserId == null)
                    || (r.OwnerTeamId != null && teamIds.Contains(r.OwnerTeamId.Value))
                    || (r.OwnerUserId != null && ownerIds.Contains(r.OwnerUserId.Value))
                    || recordIds.Contains(r.Id)
                    || (r.PipelineId.HasValue && managedPipelineIds.Contains(r.PipelineId.Value))
                );

            return (Expression<Func<TEntity, bool>>)(object)leadPredicate;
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

        var recordPipelineId = record switch
        {
            CrmOpportunity opp => (Guid?)opp.PipelineId,
            CrmLead lead => lead.PipelineId,
            _ => null,
        };

        // Section 2B Mandatory Restricted Pipeline Gate (non-bypassable by TenantAll)
        if (recordPipelineId.HasValue)
        {
            var restricted = activeGrants.RestrictedPipelineIds;
            if (
                !activeGrants.HasRestrictedPipelineOverride
                && restricted is { Count: > 0 }
                && restricted.Contains(recordPipelineId.Value)
            )
            {
                var accessible = activeGrants.AccessiblePipelineIds;
                if (accessible is null || !accessible.Contains(recordPipelineId.Value))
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

        // 7. Pipeline Manager / PipelineAll visibility on Pipeline-scoped records
        if (
            recordPipelineId.HasValue
            && activeGrants.ManagedPipelineIds is { Count: > 0 }
            && activeGrants.ManagedPipelineIds.Contains(recordPipelineId.Value)
        )
        {
            return true;
        }

        return false;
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

    public async Task<bool> CanPerformActionOnRecordAsync<TEntity>(
        TEntity record,
        Guid tenantId,
        Guid callerUserId,
        IReadOnlyCollection<Guid> callerAssignedTeamIds,
        DateTime utcNow,
        IReadOnlyCollection<string> actionCodes,
        CrmGrantEntityType? targetEntityType = null,
        CancellationToken ct = default
    )
        where TEntity : class, ICrmScopedRecord
    {
        var grants = await ResolveActiveGrantsForActionsAsync(
            tenantId,
            callerUserId,
            utcNow,
            actionCodes,
            targetEntityType,
            ct
        );
        return IsVisible(record, tenantId, callerUserId, callerAssignedTeamIds, grants);
    }
}
