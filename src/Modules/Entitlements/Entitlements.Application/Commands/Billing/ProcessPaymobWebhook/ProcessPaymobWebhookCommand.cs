using Entitlements.Application.Commands.Billing.ProcessPaymobWebhook;
using AstraFlow.Mediator;
using Core.Application.Common;

namespace Entitlements.Application.Commands.Billing.ProcessPaymobWebhook;

/// <summary>
/// Command payload record used to execute state changes for process paymob webhook command.
/// Contains fields such as Payload, HmacSignature.
/// </summary>
public sealed record ProcessPaymobWebhookCommand(
    string Payload,
    string HmacSignature
) : ICommand;
