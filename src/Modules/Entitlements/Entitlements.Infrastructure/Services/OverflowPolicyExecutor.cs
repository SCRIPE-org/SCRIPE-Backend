using Entitlements.Application.Queries.Subscriptions.GetDowngradeImpact;
using Core.Application.Abstractions;
using Entitlements.Application.Abstractions;

using Entitlements.Domain.Entities;
using Microsoft.Extensions.Logging;

namespace Entitlements.Infrastructure.Services;

/// <summary>
/// Executes overflow policies when a tenant's resources exceed the new edition's limits.
///
/// Strategies:
/// - SoftDeactivate: Deactivates/soft-deletes excess resources (LIFO order)
/// - GracefulFreeze: (Phase 2) Marks excess resources as frozen/read-only
///
/// Uses IOverflowResourceDeactivator (implemented by Identity module) for cross-module ops.
/// </summary>
public sealed class OverflowPolicyExecutor : IOverflowPolicyExecutor
{
    private readonly IOverflowResourceDeactivator _deactivator;
    private readonly ILogger<OverflowPolicyExecutor> _logger;

    public OverflowPolicyExecutor(
        IOverflowResourceDeactivator deactivator,
        ILogger<OverflowPolicyExecutor> logger
    )
    {
        _deactivator = deactivator;
        _logger = logger;
    }

    public async Task<int> ExecuteAsync(
        Guid tenantId,
        DowngradeImpactReport report,
        OverflowPolicy policy,
        CancellationToken ct = default
    )
    {
        if (!report.HasOverflow || policy == OverflowPolicy.Block)
            return 0;

        var totalAffected = 0;

        foreach (var overflow in report.Overflows)
        {
            var affected = policy switch
            {
                OverflowPolicy.SoftDeactivate => await SoftDeactivateAsync(tenantId, overflow, ct),
                OverflowPolicy.GracefulFreeze => await GracefulFreezeAsync(tenantId, overflow, ct),
                _ => 0,
            };

            totalAffected += affected;

            _logger.LogInformation(
                "OverflowPolicyExecutor: {Policy} executed for tenant {TenantId}, resource {Resource}: {Affected}/{Overflow} resolved",
                policy,
                tenantId,
                overflow.ResourceType,
                affected,
                overflow.OverflowCount
            );
        }

        return totalAffected;
    }

    private async Task<int> SoftDeactivateAsync(
        Guid tenantId,
        ResourceOverflow overflow,
        CancellationToken ct
    )
    {
        return overflow.ResourceType switch
        {
            "admin" => await _deactivator.DeactivateExcessAdminsAsync(
                tenantId,
                overflow.OverflowCount,
                ct
            ),
            "role" => await _deactivator.SoftDeleteExcessRolesAsync(
                tenantId,
                overflow.OverflowCount,
                ct
            ),
            "userGroup" => await _deactivator.SoftDeleteExcessUserGroupsAsync(
                tenantId,
                overflow.OverflowCount,
                ct
            ),
            // subTenant overflow is not auto-deactivated — too destructive
            "subTenant" => 0,
            _ => 0,
        };
    }

    private Task<int> GracefulFreezeAsync(
        Guid tenantId,
        ResourceOverflow overflow,
        CancellationToken ct
    )
    {
        // Phase 2: Mark excess resources as frozen (read-only)
        // For now, falls back to SoftDeactivate behavior
        _logger.LogWarning(
            "GracefulFreeze not yet implemented for {Resource}, falling back to SoftDeactivate",
            overflow.ResourceType
        );
        return SoftDeactivateAsync(tenantId, overflow, ct);
    }
}
