namespace Core.Application.Abstractions;

/// <summary>Outcome of verifying an API key creator principal against its bound tenant.</summary>
public enum CreatorAuthorityStatus
{
    Authorized = 0,
    CreatorInactive = 1,
    TenantMismatch = 2,
    TenantInactive = 3,
    Unavailable = 4,
}

/// <summary>
/// Tenant-bound creator security snapshot used to compute effective API key permissions,
/// role codes, FLS masks, and permission scopes without trusting <c>apiKey.Id</c> as a user ID.
/// </summary>
public sealed record CreatorAuthorityResult(
    CreatorAuthorityStatus Status,
    IReadOnlyList<string> Roles,
    IReadOnlyCollection<string> Permissions,
    IReadOnlyDictionary<string, List<string>> RestrictedFields,
    IReadOnlyDictionary<string, string> PermissionScopes,
    IReadOnlyCollection<string> PlatformOnlyCodes
)
{
    public static CreatorAuthorityResult CreatorInactive() =>
        new(
            CreatorAuthorityStatus.CreatorInactive,
            [],
            [],
            new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase),
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase),
            []
        );

    public static CreatorAuthorityResult TenantMismatch() =>
        new(
            CreatorAuthorityStatus.TenantMismatch,
            [],
            [],
            new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase),
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase),
            []
        );

    public static CreatorAuthorityResult TenantInactive() =>
        new(
            CreatorAuthorityStatus.TenantInactive,
            [],
            [],
            new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase),
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase),
            []
        );

    public static CreatorAuthorityResult Unavailable() =>
        new(
            CreatorAuthorityStatus.Unavailable,
            [],
            [],
            new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase),
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase),
            []
        );
}

/// <summary>
/// Resolves tenant-bound live creator security authority for API key authentication across
/// both monolith and split-host deployments. Implementations MUST fail closed
/// (<see cref="CreatorAuthorityStatus.Unavailable"/>) on dependency outages.
/// </summary>
public interface ICreatorSecurityAuthorityResolver
{
    /// <summary>
    /// Verifies that <paramref name="creatorId"/> is active and authorized for active
    /// <paramref name="tenantId"/>, returning stripped non-protected authority data.
    /// </summary>
    Task<CreatorAuthorityResult> ResolveForApiKeyAsync(
        Guid tenantId,
        Guid creatorId,
        CancellationToken ct = default
    );
}

/// <summary>
/// Marker interface for Identity's authoritative local <see cref="ICreatorSecurityAuthorityResolver"/>.
/// Forwarding HTTP clients must never serve the internal authority endpoint.
/// </summary>
public interface ILocalCreatorSecurityAuthorityResolver : ICreatorSecurityAuthorityResolver { }
