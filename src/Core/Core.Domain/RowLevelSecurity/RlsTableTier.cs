namespace Core.Domain.RowLevelSecurity;

/// <summary>
/// Classifies a relational database table's multi-tenant Row-Level Security (RLS) isolation policy tier.
/// </summary>
public enum RlsTableTier
{
    /// <summary>
    /// Strictly tenant-owned table with a non-nullable <c>TenantId</c> column.
    /// Rows are visible and writable only when <c>TenantId</c> matches the active session tenant
    /// (or an allowed hierarchy tenant on reads) unless an explicit elevation scope is active.
    /// </summary>
    StrictTenant = 0,

    /// <summary>
    /// Hybrid table with a nullable <c>TenantId</c> column under strict isolation.
    /// Tenant callers see and write only their own tenant rows; platform callers without drill-down
    /// see and write only <c>NULL</c> platform rows.
    /// </summary>
    HybridStrict = 1,

    /// <summary>
    /// Hybrid table with a nullable <c>TenantId</c> column supporting inherited global reads.
    /// Tenant callers read their own tenant rows plus global (<c>TenantId IS NULL</c>) rows,
    /// while writes remain strictly fenced to the caller's own tenant.
    /// </summary>
    HybridGlobalInheritedRead = 2,

    /// <summary>
    /// Child or join table without a direct <c>TenantId</c> column whose isolation is enforced
    /// via a parent foreign-key <c>EXISTS</c> predicate against a tenant-scoped parent table.
    /// </summary>
    ChildParentScoped = 3,

    /// <summary>
    /// Platform infrastructure table that stores both tenant-scoped rows and platform-wide rows
    /// using the <see cref="Guid.Empty"/> sentinel (such as sequence counters and idempotency receipts).
    /// </summary>
    PlatformInfraTenantScoped = 4,

    /// <summary>
    /// Global platform catalog, reference, or infrastructure table exempt from tenant row isolation.
    /// </summary>
    PlatformGlobal = 5,

    /// <summary>
    /// Cross-tenant identity or pre-authentication lookup table (such as accounts, domains, or tokens)
    /// that is tenant-fenced by default and accessed pre-auth only under an explicit scoped elevation.
    /// </summary>
    CrossTenantIdentity = 6,

    /// <summary>
    /// Platform-internal table with no tenant ownership whose reads and writes are strictly restricted
    /// to platform scope (<c>is_platform_scope</c>) or explicit audited elevation (<c>rls_bypass</c>).
    /// Tenant callers have zero read or write visibility.
    /// </summary>
    PlatformOnly = 7,

    /// <summary>
    /// Platform-owned global catalog or configuration table that is readable globally (<c>SELECT</c> unrestricted),
    /// while <c>INSERT</c>, <c>UPDATE</c>, and <c>DELETE</c> are strictly fenced to platform scope
    /// (<c>is_platform_scope</c>) or explicit audited elevation (<c>rls_bypass</c>).
    /// </summary>
    PlatformGlobalWriteFenced = 8,

    /// <summary>
    /// Transactional domain-event outbox table permitting authenticated tenant-scoped <c>INSERT</c>
    /// for atomic event publication alongside domain mutations, while <c>SELECT</c>, <c>UPDATE</c>,
    /// and <c>DELETE</c> are strictly restricted to platform scope or explicit audited elevation.
    /// </summary>
    OutboxWriteAppend = 9,
}
