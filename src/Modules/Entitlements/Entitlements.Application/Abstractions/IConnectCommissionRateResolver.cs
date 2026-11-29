using Entitlements.Domain.Entities;

namespace Entitlements.Application.Abstractions;

/// <summary>
/// Resolves the effective Stripe Connect commission rate for a tenant.
/// Single source of truth for the 3-level hierarchy documented on
/// <see cref="ConnectPlatformSettings"/>: TenantStripeAccount.CommissionRate (override)
/// → Edition.ConnectCommissionRate (per-edition) → ConnectPlatformSettings.GlobalCommissionRate
/// (platform default) → 0.10m hardcoded fallback.
/// Implemented in Application layer (repo-backed, no Stripe SDK dependency) so both the
/// read side (GetConnectAccountQueryHandler) and the webhook write side
/// (ProcessConnectWebhookCommandHandler) resolve identically and cannot drift.
/// </summary>
public interface IConnectCommissionRateResolver
{
    Task<decimal> ResolveAsync(
        TenantStripeAccount account,
        Guid tenantId,
        CancellationToken ct = default
    );
}
