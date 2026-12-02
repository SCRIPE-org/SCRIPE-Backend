using FluentValidation;

namespace Entitlements.Application.Commands.Billing.ProcessStripeWebhook.SubHandlers;

/// <summary>
/// Validator for ProcessPaymentIntentSucceededCommand.
/// </summary>
public sealed class ProcessPaymentIntentSucceededCommandValidator
    : AbstractValidator<ProcessPaymentIntentSucceededCommand>
{
    public ProcessPaymentIntentSucceededCommandValidator()
    {
        // Specific rules were not generated
    }
}
