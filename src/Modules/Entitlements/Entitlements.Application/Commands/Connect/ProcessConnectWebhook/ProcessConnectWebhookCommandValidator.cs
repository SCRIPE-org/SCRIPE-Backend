using Core.Application.Localization;
using Entitlements.Application.Commands.Connect.ProcessConnectWebhook;
using FluentValidation;

namespace Entitlements.Application.Commands.Connect.ProcessConnectWebhook;

/// <summary>
/// Validator for ProcessConnectWebhookCommand.
/// </summary>
public sealed class ProcessConnectWebhookCommandValidator : AbstractValidator<ProcessConnectWebhookCommand>
{
    public ProcessConnectWebhookCommandValidator()
    {
            RuleFor(v => v.StripeEventJson).NotEmpty().MaximumLength(200);
            RuleFor(v => v.StripeSignature).NotEmpty().MaximumLength(200);
    }
}
