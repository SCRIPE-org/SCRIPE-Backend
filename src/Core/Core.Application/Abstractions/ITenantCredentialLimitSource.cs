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
/// Typed provenance-preserving response returned by the Entitlements host's internal
/// credential-limit endpoint so split-host callers can distinguish explicit <c>-1</c>
/// unlimited grants from unavailable or corrupt values.
/// </summary>
public sealed record TenantCredentialLimitResponse(string Status, int? Limit)
{
    public const string FiniteStatus = "Finite";
    public const string UnlimitedStatus = "Unlimited";
    public const string UnavailableStatus = "Unavailable";

    public static TenantCredentialLimitResponse FromResolved(int? resolved) =>
        resolved switch
        {
            -1 => new(UnlimitedStatus, -1),
            >= 0 => new(FiniteStatus, resolved.Value),
            _ => new(UnavailableStatus, null),
        };
}

/// <summary>
/// The Entitlements host reads its own grants. A forwarding client must never serve
/// the internal limit endpoint, even if it can request credential limits.
/// </summary>
public interface ILocalTenantCredentialLimitSource : ITenantCredentialLimitSource { }
