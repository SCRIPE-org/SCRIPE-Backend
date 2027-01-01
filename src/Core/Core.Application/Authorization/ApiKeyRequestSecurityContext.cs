namespace Core.Application.Authorization;

/// <summary>
/// Server-owned <see cref="Microsoft.AspNetCore.Http.HttpContext.Items"/> keys populated by
/// <c>ApiKeyUsageMiddleware</c> for request-scoped API key authorization.
/// </summary>
public static class ApiKeyRequestItemKeys
{
    /// <summary>Immutable <see cref="ApiKeyEffectiveSecurityContext"/> bound to the active API key request.</summary>
    public const string EffectiveSecurityContext = "Scripe.ApiKeyEffectiveSecurityContext";
}

/// <summary>
/// Request-scoped effective security authority resolved for an authenticated <c>X-API-Key</c>
/// principal. Stored exclusively in <c>HttpContext.Items</c> so split hosts never query
/// <c>IUserPermissionCache</c> using <c>apiKey.Id</c> as a user ID and never pollute shared caches.
/// </summary>
public sealed record ApiKeyEffectiveSecurityContext(
    Guid ApiKeyId,
    Guid TenantId,
    IReadOnlyList<string> Roles,
    HashSet<string> Permissions,
    IReadOnlyDictionary<string, List<string>> RestrictedFields,
    IReadOnlyDictionary<string, string> PermissionScopes
);
