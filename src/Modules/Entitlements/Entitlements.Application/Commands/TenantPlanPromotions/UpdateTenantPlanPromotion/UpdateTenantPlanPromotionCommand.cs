using Entitlements.Application.Commands.TenantPlanPromotions.UpdateTenantPlanPromotion;
using Core.Application.Abstractions;
using Core.Application.Caching;
using AstraFlow.Mediator;
using Entitlements.Application.DTOs;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Entitlements.Application.Commands.TenantPlanPromotions.UpdateTenantPlanPromotion;

/// <summary>Update an existing promotion.</summary>
/// <remarks>
/// Implements <see cref="IBlanketRestrictedWrite"/> rather than the precise per-property
/// <see cref="IHasRestrictableFields"/> check. <see cref="DiscountValue"/> is a non-nullable
/// <c>decimal</c> that the handler always assigns unconditionally -- a 0 discount is a normal,
/// real, deliberately-set value in this domain (same as <c>SetAppPricingCommand</c>'s
/// <c>Price</c>), so if <c>DiscountValue</c> were ever restricted, a caller could zero out an
/// existing discount by sending <c>0</c> and the per-property "non-default = sent" check could
/// not distinguish that from "not sent" -- a true default-collision case per the marker-selection
/// rule, not merely the documented nullable-omission limitation. <see cref="MinimumAmount"/> is a
/// nullable <c>decimal?</c> that the handler also always assigns unconditionally (no per-field
/// null-check), so it carries the same collision risk when restricted and sent as its own default
/// (<c>null</c>). Candidates for documentation purposes: <see cref="DiscountValue"/>,
/// <see cref="MinimumAmount"/>, <see cref="Description"/>.
/// </remarks>
/// <summary>
/// Represents the UpdateTenantPlanPromotionCommand type.
/// </summary>
public sealed record UpdateTenantPlanPromotionCommand(
    string Id,
    string TenantId,
    string? TenantPlanId,
    string Code,
    string? Description,
    string DiscountType,
    decimal DiscountValue,
    int? MaxRedemptions,
    DateTime StartsAt,
    DateTime? ExpiresAt,
    bool IsActive,
    decimal? MinimumAmount,
    string? ApplicableCycles,
    bool IsAutoApplied,
    bool IsStackable
) : ICommand, IInvalidatesCache, IBlanketRestrictedWrite, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public byte[]? RowVersion { get; set; }

    public string[] CachePrefixesToInvalidate => ["TenantPlanPromotions:"];

    /// <summary>
    /// FLS write-path enforcement resource key -- matches the "tenantplanpromotions" key
    /// <c>RestrictedFieldsAuthorizationFilter</c> derives from
    /// <c>TenantPlanPromotionsController</c> (lowercased controller name minus the "Controller"
    /// suffix; no explicit <c>[Resource]</c> attribute).
    /// </summary>
    public string RestrictableResource => "tenantplanpromotions";
}
