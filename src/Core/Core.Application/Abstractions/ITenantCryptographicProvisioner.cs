using Core.Application.Common;

namespace Core.Application.Abstractions;

/// <summary>
/// Defines the contract for automatically provisioning a unique cryptographic envelope key for a tenant.
/// Ensures zero-knowledge cryptographic isolation by generating an independent secret per tenant.
/// </summary>
public interface ITenantCryptographicProvisioner
{
    /// <summary>
    /// Provisions a dedicated, unique cryptographic key for the specified tenant.
    /// Derives the tenant envelope and wraps the generated seed with the active Platform Master Key.
    /// </summary>
    /// <param name="tenantId">The unique identifier of the tenant.</param>
    /// <param name="tenantCode">The unique alphanumeric code of the tenant.</param>
    /// <param name="ct">Cancellation token for async execution.</param>
    /// <returns>A Result indicating success or failure of the provisioning process.</returns>
    Task<Result> ProvisionTenantKeyAsync(
        Guid tenantId,
        string tenantCode,
        CancellationToken ct = default
    );
}
