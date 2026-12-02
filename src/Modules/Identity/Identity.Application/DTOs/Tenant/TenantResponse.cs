namespace Identity.Application.DTOs.Tenant;

/// <summary>
/// Response DTO for tenant details (GET)
/// </summary>
public sealed record TenantResponse(
    string Id,
    string Name,
    string Code,
    string? ParentTenantId,
    string? ParentTenantName,
    int HierarchyLevel,
    string? Description,
    string? Address,
    bool IsActive,
    bool IsSuspended,
    string? SuspensionType,
    string? SuspensionReason,
    DateTime CreatedAt,
    int ChildCount,
    int AdminCount,
    string? EditionName,
    DateTime? EditionEndDate,
    // ── Domain Info ──
    string? PrimaryDomain = null,
    int DomainCount = 0,
    // ── Pricing (from Entitlements via ISubscriptionPricingSummary in Core) ──
    string? SubscriptionCurrency = null,
    decimal? SubscriptionAmount = null,
    decimal? SubscriptionAmountUsd = null,
    string? SubscriptionBillingCycle = null,
    string? SubscriptionStatus = null,
    bool HasOverrideAdjustments = false,
    // ── Admin Info ──
    string? AdminEmail = null,
    // ── Geographic Location & Timezone (Approach 1) ──
    string? CountryCode = null,
    string? TimeZone = null,
    // ── Workspace Classification ──
    string? TenantKind = null
);
