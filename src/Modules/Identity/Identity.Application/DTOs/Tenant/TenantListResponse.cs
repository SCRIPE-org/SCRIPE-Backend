namespace Identity.Application.DTOs.Tenant;

/// <summary>
/// Response DTO for tenant list (GET list)
/// </summary>
public sealed record TenantListResponse(
    string Id,
    string Name,
    string Code,
    string? ParentTenantName,
    int HierarchyLevel,
    bool IsActive,
    // ── Subscription quick-view ──
    string? EditionName = null,
    string? SubscriptionCurrency = null,
    decimal? SubscriptionAmount = null,
    string? SubscriptionStatus = null,
    // ── Domain quick-view ──
    string? PrimaryDomain = null,
    int DomainCount = 0,
    // ── Geographic Location & Timezone (Approach 1) ──
    string? CountryCode = null,
    string? TimeZone = null,
    // ── Lifecycle & Operational Metadata ──
    DateTime? CreatedAt = null,
    bool IsSuspended = false,
    // ── Workspace Classification ──
    string? TenantKind = null
);
