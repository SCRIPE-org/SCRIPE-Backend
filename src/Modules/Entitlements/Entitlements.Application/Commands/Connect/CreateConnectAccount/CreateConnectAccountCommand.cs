using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Entitlements.Application.Commands.Connect.CreateConnectAccount;
using Entitlements.Application.Abstractions;

namespace Entitlements.Application.Commands.Connect.CreateConnectAccount;

/// <summary>
/// Create a Stripe Connect Express account for a tenant and return an onboarding URL.
/// Feature-gated: requires StripeConnect.Enabled edition feature.
/// </summary>
public sealed record CreateConnectAccountCommand(string TenantId)
    : ICommand<ConnectAccountResult>,
        IRequireFeature,
        IIdempotentCommand,
        IPlatformEntitlementsRlsRequest
{
    string IPlatformEntitlementsRlsRequest.RequiredPlatformPermission => "stripe_connect.create";
    bool IPlatformEntitlementsRlsRequest.AllowDuringDrillDown => true;

    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Entitlements.StripeConnect.Enabled";
}
