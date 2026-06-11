using Entitlements.Application.Commands.Connect.CreateConnectAccount;
using Core.Application.Abstractions;
using Core.Application.Caching;
using AstraFlow.Mediator;

using Core.Application.Common;

namespace Entitlements.Application.Commands.Connect.CreateConnectAccount;

/// <summary>
/// Create a Stripe Connect Express account for a tenant and return an onboarding URL.
/// Feature-gated: requires StripeConnect.Enabled edition feature.
/// </summary>
public sealed record CreateConnectAccountCommand(string TenantId)
    : ICommand<ConnectAccountResult>, IRequireFeature
{
    public string RequiredFeatureName => "Entitlements.StripeConnect.Enabled";
}
