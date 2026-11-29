using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Entitlements.Application.Commands.Connect.ProcessConnectWebhook;

namespace Entitlements.Application.Commands.Connect.ProcessConnectWebhook;

/// <summary>
/// Process a Stripe Connect webhook event (account.updated, payout.paid, etc.).
/// </summary>
public sealed record ProcessConnectWebhookCommand(string StripeEventJson, string StripeSignature)
    : ICommand,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}
