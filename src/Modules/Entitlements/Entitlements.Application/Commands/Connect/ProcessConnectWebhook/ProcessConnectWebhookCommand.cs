using Entitlements.Application.Commands.Connect.ProcessConnectWebhook;
using Core.Application.Abstractions;
using Core.Application.Caching;
using AstraFlow.Mediator;

using Core.Application.Common;
using Core.Application.Idempotency;

namespace Entitlements.Application.Commands.Connect.ProcessConnectWebhook;

/// <summary>
/// Process a Stripe Connect webhook event (account.updated, payout.paid, etc.).
/// </summary>
public sealed record ProcessConnectWebhookCommand(
    string StripeEventJson,
    string StripeSignature
) : ICommand, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}
