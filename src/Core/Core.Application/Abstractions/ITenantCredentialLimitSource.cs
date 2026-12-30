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
