using Entitlements.Application.Commands.Connect.ProcessConnectWebhook;
using Core.Application.Localization;
using FluentValidation;

namespace Entitlements.Application.Commands.Connect.ProcessConnectWebhook;

/// <summary>
/// Validates ProcessConnectWebhookCommand.
/// OWASP: Input validation for webhook payload (A03:2021)
/// ASVS: V13.2 RESTful Web Service Verification
/// </summary>
public sealed class ProcessConnectWebhookCommandValidator : AbstractValidator<ProcessConnectWebhookCommand>
{
    public ProcessConnectWebhookCommandValidator()
    {
            RuleFor(v => v.StripeEventJson).NotEmpty().MaximumLength(200);
            RuleFor(v => v.StripeSignature).NotEmpty().MaximumLength(200);
        }
}
