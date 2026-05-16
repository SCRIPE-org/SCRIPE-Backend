using Core.Application.Abstractions;
using Core.Application.Caching;
using AstraFlow.Mediator;
using Entitlements.Application.Queries;

using Core.Application.Common;
namespace Entitlements.Application.Commands;

// ──────────────────────────────────────────────────────────────────
// STRIPE CONNECT COMMANDS
// ──────────────────────────────────────────────────────────────────

/// <summary>
/// Create a Stripe Connect Express account for a tenant and return an onboarding URL.
/// Feature-gated: requires StripeConnect.Enabled edition feature.
/// </summary>
public sealed record CreateConnectAccountCommand(string TenantId)
    : IRequest<Result<ConnectAccountResult>>, IRequireFeature
{
    public string RequiredFeatureName => "Entitlements.StripeConnect.Enabled";
}

/// <summary>Result of creating a Connect account — includes onboarding URL.</summary>
public sealed record ConnectAccountResult(
    string AccountId,
    string OnboardingUrl,
    string Status
);

/// <summary>
/// Generate a fresh onboarding link for a tenant whose link has expired.
/// </summary>
public sealed record RefreshOnboardingLinkCommand(string TenantId)
    : IRequest<Result<string>>;

/// <summary>
/// Update the global default commission rate for all tenants.
/// </summary>
public sealed record UpdateGlobalCommissionRateCommand(decimal Rate)
    : IRequest<Result>;

/// <summary>
/// Update per-tenant commission rate override (null to clear and use edition/global).
/// </summary>
public sealed record UpdateTenantCommissionRateCommand(
    string TenantId,
    decimal? Rate
) : IRequest<Result>, IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["ConnectAccounts:"];
}

/// <summary>
/// Process a Stripe Connect webhook event (account.updated, payout.paid, etc.).
/// </summary>
public sealed record ProcessConnectWebhookCommand(
    string StripeEventJson,
    string StripeSignature
) : IRequest<Result>;

/// <summary>
/// Manually sync the current tenant's Stripe Connect account data from Stripe API.
/// Updates: charges/payouts status, currency, country, disabled reason.
/// Returns the refreshed ConnectAccountResponse for immediate UI update.
/// Rate-limited per-user to prevent Stripe API abuse.
/// </summary>
public sealed record SyncMyAccountCommand(string TenantId)
    : IRequest<Result<ConnectAccountResponse>>;
