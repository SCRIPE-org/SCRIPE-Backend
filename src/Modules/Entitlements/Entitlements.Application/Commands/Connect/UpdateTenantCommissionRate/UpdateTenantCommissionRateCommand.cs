using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.Connect.UpdateTenantCommissionRate;

namespace Entitlements.Application.Commands.Connect.UpdateTenantCommissionRate;

/// <summary>
/// Update per-tenant commission rate override (null to clear and use edition/global).
/// </summary>
/// <remarks>
/// <c>Rate</c> is nullable, and <c>null</c> here is a genuine, deliberately-sendable business
/// state ("clear the tenant override back to edition/global default"), not merely "omitted from
/// the request". A precise per-property <see cref="IHasRestrictableFields"/> check treats null as
/// "not sent" and would let a restricted caller clear a protective override undetected. This
/// command implements <see cref="IBlanketRestrictedWrite"/> instead: any restriction configured
/// on "stripeconnect" refuses the entire write. See
/// <c>SCRIPE_FieldLevelSecurity_Tier2_Rollout_Plan_2026-08-27.md</c> Wave 2, handler 2.
/// </remarks>
/// <summary>
/// Represents the UpdateTenantCommissionRateCommand type.
/// </summary>
public sealed record UpdateTenantCommissionRateCommand(string TenantId, decimal? Rate)
    : ICommand,
        IInvalidatesCache,
        IBlanketRestrictedWrite,
        IIdempotentCommand,
        IPlatformEntitlementsRlsRequest
{
    string IPlatformEntitlementsRlsRequest.RequiredPlatformPermission => "stripe_connect.update";
    bool IPlatformEntitlementsRlsRequest.AllowDuringDrillDown => true;

    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public byte[]? RowVersion { get; set; }

    public string[] CachePrefixesToInvalidate => ["ConnectAccounts:"];

    /// <summary>
    /// FLS write-path enforcement resource key -- "stripeconnect", per the Wave 2 rollout plan
    /// for this handler.
    /// </summary>
    public string RestrictableResource => "stripeconnect";
}
