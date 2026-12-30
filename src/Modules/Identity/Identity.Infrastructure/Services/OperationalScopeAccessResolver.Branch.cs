using System.Text.Json;
using Core.Application.Abstractions;
using Core.Domain.Entities;
using Identity.Domain.Enums;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Strict fail-closed branch operational scope evaluation for <see cref="OperationalScopeAccessResolver"/>.
/// Unlike Venue operator scopes, branch access never consults <c>VenueOperatorScopeMode</c>, rejects
/// <c>venue.scope.override</c>, respects <see cref="ICurrentUser.IsMembershipContext"/>, and supports
/// explicit <see cref="OperationalScopeTargetKind.Branch"/> grants plus active-tenant home-branch fallback.
/// </summary>
public sealed partial class OperationalScopeAccessResolver
{
    private const string DefaultBranchOverridePermission = "branches.scope-override";

    /// <inheritdoc />
    public async Task<bool> CanAccessBranchAsync(
        Guid tenantId,
        Guid branchId,
        string? overridePermission = DefaultBranchOverridePermission,
        CancellationToken ct = default
    )
    {
        if (branchId == Guid.Empty)
        {
            return false;
        }

        var decision = await EvaluateBranchScopePolicyAsync(tenantId, overridePermission, ct);
        if (decision != ScopePolicyDecision.CheckGrants)
        {
            return decision == ScopePolicyDecision.AllowAll;
        }

        var accessible = await GetEffectiveAccessibleBranchIdsAsync(
            tenantId,
            _currentUser.Id!.Value,
            ct
        );
        return accessible.Contains(branchId);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyCollection<Guid>> GetAccessibleBranchIdsAsync(
        Guid tenantId,
        IReadOnlyCollection<Guid> branchIds,
        string? overridePermission = DefaultBranchOverridePermission,
        CancellationToken ct = default
    )
    {
        if (branchIds.Count == 0)
        {
            return Array.Empty<Guid>();
        }

        var distinctCandidates = branchIds.Where(id => id != Guid.Empty).Distinct().ToArray();
        if (distinctCandidates.Length == 0)
        {
            return Array.Empty<Guid>();
        }

        var decision = await EvaluateBranchScopePolicyAsync(tenantId, overridePermission, ct);
        if (decision != ScopePolicyDecision.CheckGrants)
        {
            return decision == ScopePolicyDecision.AllowAll
                ? distinctCandidates
                : Array.Empty<Guid>();
        }

        var accessible = await GetEffectiveAccessibleBranchIdsAsync(
            tenantId,
            _currentUser.Id!.Value,
            ct
        );
        return distinctCandidates.Where(accessible.Contains).ToArray();
    }

    /// <inheritdoc />
    public async Task<bool> HasTenantWideScopeAsync(
        Guid tenantId,
        string? overridePermission = "branches.scope-override",
        CancellationToken ct = default
    )
    {
        if (tenantId == Guid.Empty)
        {
            return false;
        }

        var decision = await EvaluateBranchScopePolicyAsync(tenantId, overridePermission, ct);
        if (decision == ScopePolicyDecision.AllowAll)
        {
            return true;
        }

        if (decision != ScopePolicyDecision.CheckGrants || _currentUser.IsPersonalAccessToken)
        {
            return false;
        }

        return await _grants.HasActiveTenantContextGrantAsync(_currentUser.Id!.Value, tenantId, ct);
    }

    private async Task<ScopePolicyDecision> EvaluateBranchScopePolicyAsync(
        Guid tenantId,
        string? overridePermission,
        CancellationToken ct
    )
    {
        if (
            tenantId == Guid.Empty
            || !_currentUser.IsAuthenticated
            || !_currentUser.IsOperationalUser
            || _currentUser.Id is not { } userId
        )
        {
            return ScopePolicyDecision.DenyAll;
        }

        if (_currentUser.IsSystemProtectedUser && !_currentUser.IsPersonalAccessToken)
        {
            return ScopePolicyDecision.AllowAll;
        }

        if (!_currentUser.CanAccessTenant(tenantId))
        {
            return ScopePolicyDecision.DenyAll;
        }

        var tenant = await _tenants.GetByIdAsync(tenantId, ct);
        if (tenant is null || tenant.IsDeleted || !tenant.IsActive || tenant.IsSuspended)
        {
            return ScopePolicyDecision.DenyAll;
        }

        if (!_currentUser.IsMembershipContext && !_currentUser.IsPersonalAccessToken)
        {
            var owner = await _users.GetProtectedUserAsync(tenantId, ct);
            if (owner?.Id == userId)
            {
                return ScopePolicyDecision.AllowAll;
            }
        }

        var normalizedOverride = string.IsNullOrWhiteSpace(overridePermission)
            ? null
            : overridePermission.Trim();
        if (
            !string.IsNullOrWhiteSpace(normalizedOverride)
            && !string.Equals(
                normalizedOverride,
                OverridePermission,
                StringComparison.OrdinalIgnoreCase
            )
            && _currentUser.HasPermissionForTenant(normalizedOverride, tenantId)
        )
        {
            await _audit.WriteLogAsync(
                new AuditLog
                {
                    EventType = AuditEventTypes.HierarchyAccess,
                    EntityType = "BranchOperationalScopeOverride",
                    EntityId = tenantId.ToString("D"),
                    UserId = userId,
                    TenantId = tenantId,
                    IsOperationalUser = true,
                    NewValues = JsonSerializer.Serialize(new { permission = normalizedOverride }),
                    ModuleTag = "Identity",
                    IsSuccess = true,
                    Timestamp = DateTime.UtcNow,
                },
                ct
            );

            return ScopePolicyDecision.AllowAll;
        }

        return ScopePolicyDecision.CheckGrants;
    }

    private async Task<HashSet<Guid>> GetEffectiveAccessibleBranchIdsAsync(
        Guid tenantId,
        Guid userId,
        CancellationToken ct
    )
    {
        var utcNow = DateTime.UtcNow;
        var grants = await _grants.GetActiveForUserAndTenantAsync(userId, tenantId, ct);
        var accessible = grants
            .Where(g =>
                g.TargetKind == OperationalScopeTargetKind.Branch && IsGrantEffective(g, utcNow)
            )
            .Select(g => g.TargetId)
            .ToHashSet();

        // Empty CompositePersonnelDirectoryReader registered by Core without registered personnel
        // directory sources must not shadow IStaffReader in live DI; once any
        // IPersonnelDirectorySource exists, never fall back to IStaffReader so Hrms.Enabled=false
        // cannot bypass feature gating.
        var activePersonnelReader =
            _personnelReader is not null
            && (
                _hasPersonnelSources
                || _personnelReader
                    is not Core.Application.Services.CompositePersonnelDirectoryReader
            )
                ? _personnelReader
                : null;

        if (
            (activePersonnelReader is not null || _staffReader is not null)
            && _ownershipVerifiers is not null
        )
        {
            var assignedUnitIds = activePersonnelReader is not null
                ? await activePersonnelReader.GetAssignedOrganizationUnitIdsForUserAsync(
                    tenantId,
                    userId,
                    ct
                )
                : await _staffReader!.GetAssignedOrganizationUnitIdsForUserAsync(
                    tenantId,
                    userId,
                    ct
                );

            foreach (var unitId in assignedUnitIds)
            {
                if (unitId == Guid.Empty || accessible.Contains(unitId))
                {
                    continue;
                }

                foreach (var verifier in _ownershipVerifiers)
                {
                    var verified = await verifier.VerifyAsync(tenantId, "Branch", unitId, ct);
                    if (verified is { BelongsToTenant: true })
                    {
                        accessible.Add(unitId);
                        break;
                    }
                }
            }
        }

        return accessible;
    }
}
