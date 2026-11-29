namespace Identity.Application.DTOs.IdentityContext;

/// <summary>
/// Represents a resolved permission scope grant for an actor.
/// </summary>
public sealed record EffectiveScopeResponse(string PermissionCode, string Scope);
