using Entitlements.Application.Commands.Connect.ProcessConnectWebhook;
using Core.Application.Abstractions;
using Core.Application.Caching;
using AstraFlow.Mediator;

using Core.Application.Common;

namespace Entitlements.Application.Commands.Connect.ProcessConnectWebhook;

/// <summary>
/// Process a Stripe Connect webhook event (account.updated, payout.paid, etc.).
/// </summary>
public sealed record ProcessConnectWebhookCommand(
    string StripeEventJson,
    string StripeSignature
) : ICommand;
