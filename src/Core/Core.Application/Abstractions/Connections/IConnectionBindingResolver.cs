namespace Core.Application.Abstractions.Connections;

/// <summary>
/// Resolution status for tenant/provider/account connection bindings.
/// </summary>
public enum ConnectionBindingResolutionStatus
{
    Resolved = 0,
    NotFound = 1,
    AmbiguousSelection = 2,
    Revoked = 3,
    PurposeDenied = 4,
    AccountMismatch = 5,
    Unavailable = 6,
}

/// <summary>
/// Minimum connection contract descriptor separating ownership, verification, use, and administration.
/// </summary>
public sealed record ConnectionBindingDescriptor(
    Guid ConnectionId,
    Guid TenantId,
    string ProviderKey,
    string ExternalAccountId,
    string OwnerPrincipalType,
    bool IsActive,
    bool IsVerified,
    bool AllowsUse,
    bool AllowsAdministration,
    IReadOnlySet<string> AllowedPurposes,
    DateTimeOffset ObservedAtUtc
)
{
    /// <summary>Refresh is denied unless the owning resolver supplies a current, explicit grant.</summary>
    public ConnectorRefreshGrant? RefreshGrant { get; init; }
}

/// <summary>
/// Owner-issued refresh authority for one operation. Revision identifies the authorization,
/// not an access token. Owners must change it on revocation, replacement or scope change.
/// </summary>
public sealed record ConnectorRefreshGrant(
    Guid Revision,
    Guid TenantId,
    Guid ConnectionId,
    string ProviderKey,
    string ExternalAccountId,
    Guid ActorPrincipalId,
    string Purpose,
    string Capability,
    string ContractVersion,
    DateTimeOffset ExpiresAtUtc
)
{
    internal bool Authorizes(ConnectorOperationContext context, DateTimeOffset now) =>
        Revision != Guid.Empty
        && TenantId == context.TenantId
        && ConnectionId == context.ConnectionId
        && ProviderKey == context.ProviderKey
        && ExternalAccountId == context.ExternalAccountId
        && ActorPrincipalId == context.ActorPrincipalId
        && Purpose == context.Purpose
        && Capability == context.RequiredCapability
        && ContractVersion == context.ContractVersion
        && ExpiresAtUtc > now;

    /// <inheritdoc />
    public override string ToString() => "ConnectorRefreshGrant(redacted)";
}

/// <summary>
/// Outcome of resolving a deterministic connection binding for an operation.
/// </summary>
public sealed record ConnectionBindingResolution(
    ConnectionBindingResolutionStatus Status,
    ConnectionBindingDescriptor? Binding = null,
    string? DiagnosticCode = null
);

/// <summary>
/// Resolves a deterministic tenant connection binding over owning-module connection records
/// without falling back to unsorted first rows or global platform defaults on ambiguity.
/// </summary>
public interface IConnectionBindingResolver
{
    /// <summary>
    /// Resolves and authorizes a connection binding for operational use.
    /// </summary>
    Task<ConnectionBindingResolution> ResolveUseBindingAsync(
        Guid tenantId,
        string providerKey,
        Guid? explicitConnectionId,
        string externalAccountId,
        string purpose,
        Guid actorPrincipalId,
        CancellationToken ct = default
    );
}
