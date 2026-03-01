using Entitlements.Application.Queries;

namespace Entitlements.Application.Abstractions;

/// <summary>
/// Validates whether a tenant can safely downgrade to a target edition
/// by comparing current resource counts against the new edition's limits.
/// </summary>
public interface IDowngradeImpactValidator
{
    /// <summary>
    /// Compute the downgrade impact report for a tenant switching to a target edition.
    /// Returns overflow details for any resource that exceeds the new edition's limits.
    /// </summary>
    Task<DowngradeImpactReport> ValidateAsync(
        Guid tenantId,
        Guid targetEditionId,
        CancellationToken ct = default
    );
}
