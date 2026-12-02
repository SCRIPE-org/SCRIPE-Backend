namespace Identity.Application.DTOs.IdentityContext;

/// <summary>
/// Represents an explicit permission scope grant assigned to a principal.
/// </summary>
public sealed record ScopeGrantResponse(
    string Id,
    string PermissionResource,
    string PermissionAction,
    string Scope,
    string? Reason,
    DateTime GrantedAt,
    DateTime? ExpiresAt,
    bool IsRevoked
);
