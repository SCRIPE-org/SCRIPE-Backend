using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Idempotency;
using Entitlements.Application.Commands.Billing.ProcessStripeWebhook;

namespace Entitlements.Application.Commands.Billing.ProcessStripeWebhook;

/// <summary>
/// Command payload record used to execute state changes for process stripe webhook command.
/// Contains fields such as Payload, SignatureHeader.
/// </summary>
public sealed record ProcessStripeWebhookCommand(string Payload, string SignatureHeader)
    : ICommand,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}
