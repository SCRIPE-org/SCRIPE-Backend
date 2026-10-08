using FluentValidation;

namespace Entitlements.Application.Commands.Billing.ProcessPayPalWebhook;

/// <summary>
/// Validator for ProcessPayPalWebhookCommandValidator.
/// </summary>
public sealed class ProcessPayPalWebhookCommandValidator : AbstractValidator<ProcessPayPalWebhookCommand>
{
    public ProcessPayPalWebhookCommandValidator()
    {
            RuleFor(v => v.Payload).NotEmpty().MaximumLength(200);
            RuleFor(v => v.SignatureHeaders).NotEmpty().MaximumLength(200);
        }
}
