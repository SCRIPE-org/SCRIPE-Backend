namespace Core.Application.Abstractions;

/// <summary>
/// Resolves ad-hoc, per-admin scope-grant overrides (Wave 2A-02: Identity.Domain.Entities.ScopeGrant).
/// Implemented in Identity.Infrastructure and consumed by Core.Infrastructure.Services.DataScopeService
/// as an optional dependency — Core cannot reference Identity directly, so this abstraction lives
/// in Core.Application and is satisfied by DI at the composition root.
/// </summary>
public interface IScopeGrantResolver
{
    /// <summary>
    /// Returns the active (non-revoked, non-expired) grant for this admin+permission,
    /// including its expiry, or null if no grant exists. Takes priority over
    /// RolePermission.ScopeOverride when present.
    /// </summary>
    Task<ActiveScopeGrant?> GetActiveGrantAsync(
        Guid adminId,
        string permissionCode,
        CancellationToken ct = default
    );
}

public sealed record ActiveScopeGrant(
    string Scope,
    DateTime? ExpiresAt,
    string? RecordScope = null
);
