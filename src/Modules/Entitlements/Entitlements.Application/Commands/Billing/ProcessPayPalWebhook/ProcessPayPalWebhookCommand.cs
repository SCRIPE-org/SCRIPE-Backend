using Entitlements.Application.Commands.Billing.ProcessPayPalWebhook;
using AstraFlow.Mediator;
using Core.Application.Common;

namespace Entitlements.Application.Commands.Billing.ProcessPayPalWebhook;

/// <summary>
/// Command payload record used to execute state changes for process pay pal webhook command.
/// Contains fields such as Payload, SignatureHeaders.
/// </summary>
public sealed record ProcessPayPalWebhookCommand(
    string Payload,
    string SignatureHeaders
) : ICommand;
