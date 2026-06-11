
using Entitlements.Application.Queries.Subscriptions.GetDowngradeImpact;
using Entitlements.Domain.Entities;

namespace Entitlements.Application.Abstractions;

/// <summary>
/// Executes overflow policies when a tenant's resources exceed the new edition's limits.
/// Called during edition change/downgrade when the policy is not Block.
/// </summary>
public interface IOverflowPolicyExecutor
{
    /// <summary>
    /// Execute the specified overflow policy to resolve excess resources.
    /// </summary>
    /// <param name="tenantId">The tenant being downgraded.</param>
    /// <param name="report">The downgrade impact report listing all overflows.</param>
    /// <param name="policy">The policy to execute (GracefulFreeze or SoftDeactivate).</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Number of resources affected.</returns>
    Task<int> ExecuteAsync(
        Guid tenantId,
        DowngradeImpactReport report,
        OverflowPolicy policy,
        CancellationToken ct = default
    );
}
