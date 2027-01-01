namespace Core.Application.Abstractions.Connections;

/// <summary>
/// Candidate connection record supplied by an owning module catalog for deterministic
/// multi-account resolution and ambiguity detection.
/// </summary>
public sealed record ConnectionBindingCandidate(
    Guid ConnectionId,
    Guid TenantId,
    string ProviderKey,
    string ExternalAccountId,
    string OwnerPrincipalType,
    bool IsDefault,
    bool IsPlatformManaged,
    bool IsActive,
    bool IsVerified,
    bool AllowsUse,
    bool AllowsAdministration,
    IReadOnlySet<string> AllowedPurposes,
    DateTimeOffset ObservedAtUtc
)
{
    /// <summary>Converts this candidate into a runtime <see cref="ConnectionBindingDescriptor"/>.</summary>
    public ConnectionBindingDescriptor ToDescriptor() =>
        new(
            ConnectionId,
            TenantId,
            ProviderKey,
            ExternalAccountId,
            OwnerPrincipalType,
            IsActive,
            IsVerified,
            AllowsUse,
            AllowsAdministration,
            AllowedPurposes,
            ObservedAtUtc
        );
}
