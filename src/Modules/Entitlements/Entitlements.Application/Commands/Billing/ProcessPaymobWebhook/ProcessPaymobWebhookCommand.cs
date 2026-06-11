using Entitlements.Application.Commands.Billing.ProcessPaymobWebhook;
using AstraFlow.Mediator;
using Core.Application.Common;

namespace Entitlements.Application.Commands.Billing.ProcessPaymobWebhook;

/// <summary>
/// Command to process an incoming Paymob webhook callback.
/// Contains the raw payload and HMAC-SHA512 signature for verification.
/// </summary>
public sealed record ProcessPaymobWebhookCommand(
    string Payload,
    string HmacSignature
) : ICommand;
