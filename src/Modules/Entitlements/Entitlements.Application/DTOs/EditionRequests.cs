
using System.ComponentModel.DataAnnotations;

namespace Entitlements.Application.DTOs;

/// <summary>Request DTO for creating an edition.</summary>
public sealed record CreateEditionRequest(
    [Required][MaxLength(200)] string Name,
    [MaxLength(300)] string? DisplayNameEn,
    [MaxLength(300)] string? DisplayNameAr,
    [MaxLength(1000)] string? Description,
    [MaxLength(200)] string? Tagline,
    [MaxLength(1000)] string? RecommendationLabels,
    string? FallbackEditionId,
    List<SetEditionFeatureRequest>? Features,
    // ── Category ──
    string? EditionCategoryId = null,
    // ── Billing Controls ──
    bool AllowMonthly = true,
    bool AllowYearly = true,
    bool AllowLifetime = true,
    bool AllowTrial = true,
    int TrialDurationDays = 14,
    bool TrialIsFree = true,
    int TrialDiscountPercent = 100,
    int GracePeriodDays = 0,
    int MaxActiveSubscriptions = -1,
    int TierLevel = 0,
    // ── Self-Service Controls ──
    bool IsSelfServiceEnabled = true,
    bool IsContactSalesOnly = false
);

/// <summary>Request DTO for updating an edition.</summary>
public sealed record UpdateEditionRequest(
    [Required][MaxLength(200)] string Name,
    [MaxLength(300)] string? DisplayNameEn,
    [MaxLength(300)] string? DisplayNameAr,
    [MaxLength(1000)] string? Description,
    [MaxLength(200)] string? Tagline,
    [MaxLength(1000)] string? RecommendationLabels,
    string? FallbackEditionId,
    string? OverflowPolicy,
    // ── Category ──
    string? EditionCategoryId = null,
    // ── Billing Controls ──
    bool? AllowMonthly = null,
    bool? AllowYearly = null,
    bool? AllowLifetime = null,
    bool? AllowTrial = null,
    int? TrialDurationDays = null,
    bool? TrialIsFree = null,
    int? TrialDiscountPercent = null,
    int? GracePeriodDays = null,
    int? MaxActiveSubscriptions = null,
    int? TierLevel = null,
    // ── Self-Service Controls ──
    bool? IsSelfServiceEnabled = null,
    bool? IsContactSalesOnly = null
)
{ public byte[]? RowVersion { get; set; } }

/// <summary>Request DTO for setting a feature value on an edition.</summary>
public sealed record SetEditionFeatureRequest(
    [Required] string FeatureId,
    [Required][MaxLength(500)] string Value,
    /// <summary>Custom display label override (English) for this feature on plan cards.</summary>
    [MaxLength(500)] string? DisplayLabelEn = null,
    /// <summary>Custom display label override (Arabic) for this feature on plan cards.</summary>
    [MaxLength(500)] string? DisplayLabelAr = null
);
