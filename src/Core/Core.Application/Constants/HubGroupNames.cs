namespace Core.Application.Constants;

/// <summary>
/// Centralized SignalR group name constants.
/// Used by AuditHub and AuditService to avoid magic strings.
/// </summary>
public static class HubGroupNames
{
    /// <summary>Super-admin group — receives all events across tenants.</summary>
    public const string Global = "global";

    /// <summary>Prefix for tenant-scoped groups (format: "tenant:{tenantId}").</summary>
    public const string TenantPrefix = "tenant:";

    /// <summary>Builds the tenant group name from a tenant ID.</summary>
    public static string ForTenant(Guid tenantId) => $"{TenantPrefix}{tenantId}";

    /// <summary>Builds the tenant group name from a string tenant ID.</summary>
    public static string ForTenant(string tenantId) => $"{TenantPrefix}{tenantId}";
}
