using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Idempotency;
using Entitlements.Application.Commands.Billing.ProcessPayPalWebhook;

namespace Entitlements.Application.Commands.Billing.ProcessPayPalWebhook;

/// <summary>
/// Command payload record used to execute state changes for process pay pal webhook command.
/// Contains fields such as Payload, SignatureHeaders.
/// </summary>
public sealed record ProcessPayPalWebhookCommand(string Payload, string SignatureHeaders)
    : ICommand,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}
