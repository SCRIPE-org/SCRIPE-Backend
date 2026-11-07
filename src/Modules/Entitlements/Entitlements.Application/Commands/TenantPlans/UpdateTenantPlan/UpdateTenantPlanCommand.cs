using Entitlements.Application.Commands.TenantPlans.UpdateTenantPlan;
using Core.Application.Abstractions;
using Core.Application.Caching;
using AstraFlow.Mediator;
using Entitlements.Application.DTOs;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Entitlements.Application.Commands.TenantPlans.UpdateTenantPlan;

/// <summary>Update an existing tenant plan (replaces feature and price lists).</summary>
/// <remarks>
/// Implements <see cref="IBlanketRestrictedWrite"/> rather than the precise per-property
/// <see cref="IHasRestrictableFields"/> check: <see cref="Features"/> and <see cref="Prices"/>
/// are full-replace child collections (soft-delete-all-then-rebuild, per the handler), so no
/// named property maps to an individual feature/price field, and <c>Prices</c> carries a genuine
/// financial <c>Amount</c> with no per-entry visibility. Per
/// <c>SCRIPE_FieldLevelSecurity_Write_Path_Finding.md</c> Â§4b/Â§10, this is structurally forced --
/// any restriction configured on the "tenantplans" resource refuses the entire write. Candidates
/// for documentation purposes: <see cref="Description"/>, <see cref="DisplayNameEn"/>,
/// <see cref="DisplayNameAr"/>, <see cref="Prices"/>.
/// </remarks>
/// <summary>
/// Represents the UpdateTenantPlanCommand type.
/// </summary>
public sealed record UpdateTenantPlanCommand(
    string Id,
    string TenantId,
    string Name,
    string? DisplayNameEn,
    string? DisplayNameAr,
    string? Description,
    string? Tagline,
    bool IsActive,
    bool IsPublic,
    string? BadgeText,
    string? Color,
    string? IconName,
    int? MaxSubscribers,
    int MaxUsers,
    bool AllowMonthly,
    bool AllowYearly,
    bool AllowLifetime,
    bool AllowTrial,
    bool IsSelfServiceEnabled,
    bool IsContactSalesOnly,
    int TrialDays,
    int GracePeriodDays,
    string? FallbackPlanId,
    int TierLevel,
    int SortOrder,
    IReadOnlyList<UpsertTenantPlanFeatureRequest>? Features,
    IReadOnlyList<UpsertTenantPlanPriceRequest>? Prices
) : ICommand, IInvalidatesCache, IWebhookEmitter, IBlanketRestrictedWrite, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public byte[]? RowVersion { get; set; }

    public string[] CachePrefixesToInvalidate => ["TenantPlans:"];
    public string WebhookEventType => "tenant_plan.updated";

    /// <summary>
    /// FLS write-path enforcement resource key -- matches the "tenantplans" key
    /// <c>RestrictedFieldsAuthorizationFilter</c> derives from <c>TenantPlansController</c>
    /// (lowercased controller name minus the "Controller" suffix; no explicit
    /// <c>[Resource]</c> attribute).
    /// </summary>
    public string RestrictableResource => "tenantplans";
}
