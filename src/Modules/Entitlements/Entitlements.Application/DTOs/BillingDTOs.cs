using Core.Domain.Enums;

namespace Entitlements.Application.DTOs;

// ═══════════════════════════════════════════════════════════════
// Invoice DTOs
// ═══════════════════════════════════════════════════════════════

/// <summary>Full invoice detail response.</summary>
public sealed record InvoiceResponse(
    string Id,
    string TenantId,
    string InvoiceNumber,
    string Scope,        // "Platform" or "Tenant"
    string Status,       // Draft, Finalized, Paid, Void, Refunded
    DateTime IssueDate,
    DateTime? DueDate,
    string Currency,
    decimal Subtotal,
    decimal TaxAmount,
    decimal TotalAmount,
    decimal? PaidAmount,
    DateTime? PaidAt,
    string? StripeInvoiceId,
    string? StripeInvoiceUrl,
    string? StripeInvoicePdf,
    string? Notes,
    DateTime CreatedAt,
    List<InvoiceLineItemResponse> LineItems);

/// <summary>Invoice list item (lightweight).</summary>
public sealed record InvoiceListResponse(
    string Id,
    string TenantId,
    string InvoiceNumber,
    string Scope,
    string Status,
    DateTime IssueDate,
    DateTime? DueDate,
    string Currency,
    decimal TotalAmount,
    DateTime? PaidAt,
    DateTime CreatedAt);

/// <summary>Invoice line item response.</summary>
public sealed record InvoiceLineItemResponse(
    string Id,
    string Description,
    int Quantity,
    decimal UnitPrice,
    decimal LineTotal,
    string? EditionName,
    string? PlanName);

// ═══════════════════════════════════════════════════════════════
// Tenant Plan DTOs
// ═══════════════════════════════════════════════════════════════

/// <summary>Full Tenant Plan response with features.</summary>
public sealed record TenantPlanResponse(
    string Id,
    string TenantId,
    string Name,
    string? Description,
    decimal Price,
    string Currency,
    string BillingCycle,
    bool IsActive,
    bool IsDefault,
    int SortOrder,
    string PaymentMode,
    string? StripeProductId,
    string? StripePriceId,
    int? TrialDays,
    int ActiveSubscribers,
    DateTime CreatedAt,
    List<TenantPlanFeatureResponse> Features);

/// <summary>Plan list item (lightweight).</summary>
public sealed record TenantPlanListResponse(
    string Id,
    string TenantId,
    string Name,
    decimal Price,
    string Currency,
    string BillingCycle,
    bool IsActive,
    bool IsDefault,
    string PaymentMode,
    int ActiveSubscribers,
    DateTime CreatedAt);

/// <summary>Plan feature response.</summary>
public sealed record TenantPlanFeatureResponse(
    string Id,
    string FeatureKey,
    string Value,
    bool IsIncluded,
    string? DisplayName);

// ═══════════════════════════════════════════════════════════════
// User Subscription DTOs
// ═══════════════════════════════════════════════════════════════

/// <summary>Full user subscription detail.</summary>
public sealed record UserSubscriptionResponse(
    string Id,
    string TenantId,
    string UserId,
    string TenantPlanId,
    string PlanName,
    string Status,
    string AssignedBy,
    DateTime StartDate,
    DateTime? EndDate,
    DateTime? TrialEndsAt,
    string? StripeSubscriptionId,
    DateTime CreatedAt);

/// <summary>User subscription list item.</summary>
public sealed record UserSubscriptionListResponse(
    string Id,
    string UserId,
    string PlanName,
    string Status,
    DateTime StartDate,
    DateTime? EndDate,
    DateTime CreatedAt);

// ═══════════════════════════════════════════════════════════════
// Tenant Payment Configuration DTOs
// ═══════════════════════════════════════════════════════════════

/// <summary>Full payment config response.</summary>
public sealed record TenantPaymentConfigResponse(
    string Id,
    string TenantId,
    string PaymentMode,
    string? StripeConnectedAccountId,
    bool IsStripeOnboardingComplete,
    DateTime? OnboardingCompletedAt,
    decimal? CommissionPercent,
    decimal? CommissionFixed,
    bool PayoutsEnabled,
    string? DefaultCurrency,
    DateTime CreatedAt);

// ═══════════════════════════════════════════════════════════════
// Revenue Analytics DTOs
// ═══════════════════════════════════════════════════════════════

/// <summary>Platform revenue summary.</summary>
public sealed record RevenueSummaryResponse(
    decimal TotalGrossRevenue,
    decimal TotalPlatformFees,
    decimal TotalNetToTenants,
    int TotalTransactions,
    string Currency,
    List<RevenueByTenantResponse> TopTenants);

/// <summary>Revenue breakdown by tenant.</summary>
public sealed record RevenueByTenantResponse(
    string TenantId,
    string TenantName,
    decimal GrossAmount,
    decimal PlatformFee,
    decimal NetToTenant,
    int TransactionCount);

// ═══════════════════════════════════════════════════════════════
// Module Feature Definition DTOs
// ═══════════════════════════════════════════════════════════════

/// <summary>Module feature definition response.</summary>
public sealed record ModuleFeatureDefinitionResponse(
    string Id,
    string Key,
    string ModuleName,
    string DisplayNameEn,
    string? DisplayNameAr,
    string ValueType,
    string DefaultValue,
    string? Description,
    bool IsEnforceable,
    string? Category,
    int SortOrder);

// ═══════════════════════════════════════════════════════════════
// Usage Dashboard DTOs (Gap 2.13)
// ═══════════════════════════════════════════════════════════════

/// <summary>Tenant admin usage dashboard — full data.</summary>
public sealed record TenantUsageDashboardResponse(
    int TotalUsers,
    int ActiveSubscriptions,
    int TrialUsers,
    int ChurnedThisPeriod,
    double ChurnRatePercent,
    List<PlanDistributionItem> PlanDistribution,
    List<FeatureUsageItem> FeatureUsage,
    List<TopUserUsageItem> TopUsers);

/// <summary>Pie chart: how many users on each plan.</summary>
public sealed record PlanDistributionItem(
    string PlanId,
    string PlanName,
    int UserCount,
    double Percentage);

/// <summary>Bar chart: feature usage vs quota.</summary>
public sealed record FeatureUsageItem(
    string FeatureKey,
    string FeatureDisplayName,
    long CurrentUsage,
    long? QuotaLimit,
    double UsagePercent);

/// <summary>Top users by feature consumption.</summary>
public sealed record TopUserUsageItem(
    string UserId,
    string? UserName,
    string? Email,
    long TotalUsage,
    string TopFeature);
