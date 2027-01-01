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
);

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
