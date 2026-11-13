using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Entitlements.Application.Commands.Connect.SyncCurrentTenantConnectAccount;
using Entitlements.Application.Queries.Connect;

namespace Entitlements.Application.Commands.Connect.SyncCurrentTenantConnectAccount;

/// <summary>
/// Manually sync the current tenant's Stripe Connect account data from Stripe API.
/// Updates: charges/payouts status, currency, country, disabled reason.
/// Returns the refreshed ConnectAccountResponse for immediate UI update.
/// Rate-limited per-user to prevent Stripe API abuse.
/// </summary>
public sealed record SyncCurrentTenantConnectAccountCommand(string TenantId)
    : ICommand<ConnectAccountResponse>,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}
