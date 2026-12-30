namespace Core.Application.Abstractions;

/// <summary>
/// A credential-specific read by the feature owner. Null means authority could not be
/// established. Only an explicit tenant override or effective edition can return -1.
/// </summary>
public interface ITenantCredentialLimitSource
{
    const string FeatureName = "Integrations.ApiKeys.MaxPerTenant";

    Task<int?> GetCredentialLimitAsync(Guid tenantId, CancellationToken ct);
}

/// <summary>
/// The Entitlements host reads its own grants. A forwarding client must never serve
/// the internal limit endpoint, even if it can request credential limits.
/// </summary>
public interface ILocalTenantCredentialLimitSource : ITenantCredentialLimitSource { }
