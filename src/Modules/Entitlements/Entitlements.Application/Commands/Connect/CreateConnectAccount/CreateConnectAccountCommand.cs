using Entitlements.Application.Commands.Connect.CreateConnectAccount;
using Core.Application.Abstractions;
using Core.Application.Caching;
using AstraFlow.Mediator;

using Core.Application.Common;
using Core.Application.Idempotency;

namespace Entitlements.Application.Commands.Connect.CreateConnectAccount;

/// <summary>
/// Create a Stripe Connect Express account for a tenant and return an onboarding URL.
/// Feature-gated: requires StripeConnect.Enabled edition feature.
/// </summary>
public sealed record CreateConnectAccountCommand(string TenantId)
    : ICommand<ConnectAccountResult>, IRequireFeature, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Entitlements.StripeConnect.Enabled";
}
