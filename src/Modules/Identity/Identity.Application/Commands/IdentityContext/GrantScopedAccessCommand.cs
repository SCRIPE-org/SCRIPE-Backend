using Core.Application.Abstractions;

namespace Identity.Application.Commands.IdentityContext;

/// <summary>Issues an ad-hoc ScopeGrant to an admin for a specific permission.</summary>
/// <summary>
/// Represents the GrantScopedAccessCommand type.
/// </summary>
public sealed record GrantScopedAccessCommand(
    string AdminId,
    string PermissionResource,
    string PermissionAction,
    string Scope,
    string? Reason,
    DateTime? ExpiresAt
) : ICommand<string>;
