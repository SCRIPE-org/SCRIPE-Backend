using Entitlements.Application.Commands.Billing.ProcessPayPalWebhook;
using AstraFlow.Mediator;
using Core.Application.Common;

namespace Entitlements.Application.Commands.Billing.ProcessPayPalWebhook;

/// <summary>
/// Command to process an incoming PayPal webhook event.
/// Contains the raw payload and serialized signature headers for verification.
/// </summary>
public sealed record ProcessPayPalWebhookCommand(
    string Payload,
    string SignatureHeaders
) : ICommand;
