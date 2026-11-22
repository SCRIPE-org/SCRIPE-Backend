namespace Core.Application.Abstractions;

/// <summary>
/// Core abstraction for resolving tenant admin contact information.
/// Implemented by the Identity module so Entitlements can send tenant-scoped
/// emails without referencing Identity.Domain directly.
/// </summary>
public interface ITenantAdminEmailResolver
{
    /// <summary>
    /// Resolves the primary (protected) admin's email and display name for a tenant.
    /// Returns null if no protected admin exists for the tenant.
    /// </summary>
    Task<TenantAdminContact?> ResolveAsync(Guid tenantId, CancellationToken ct = default);
}

/// <summary>
/// Lightweight DTO carrying the minimum contact info needed for notifications and admin lookup.
/// Lives in Core so it can be consumed by any module.
/// </summary>
public record TenantAdminContact(
    string Email,
    string DisplayName,
    string TenantName,
    string TenantCode,
    Guid? AdminId = null
);
