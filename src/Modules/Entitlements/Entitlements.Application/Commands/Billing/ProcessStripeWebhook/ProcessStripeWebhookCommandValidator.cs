using FluentValidation;

namespace Entitlements.Application.Commands.Billing.ProcessStripeWebhook;

/// <summary>
/// Validator for ProcessStripeWebhookCommandValidator.
/// </summary>
public sealed class ProcessStripeWebhookCommandValidator : AbstractValidator<ProcessStripeWebhookCommand>
{
    public ProcessStripeWebhookCommandValidator()
    {
            RuleFor(v => v.Payload).NotEmpty().MaximumLength(200);
            RuleFor(v => v.SignatureHeader).NotEmpty().MaximumLength(200);
        }
}
