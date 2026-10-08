using FluentValidation;

namespace Entitlements.Application.Commands.Billing.ProcessPaymobWebhook;

/// <summary>
/// Validator for ProcessPaymobWebhookCommand.
/// </summary>
public sealed class ProcessPaymobWebhookCommandValidator : AbstractValidator<ProcessPaymobWebhookCommand>
{
    public ProcessPaymobWebhookCommandValidator()
    {
            RuleFor(v => v.Payload).NotEmpty().MaximumLength(200);
            RuleFor(v => v.HmacSignature).NotEmpty().MaximumLength(200);
    }
}
