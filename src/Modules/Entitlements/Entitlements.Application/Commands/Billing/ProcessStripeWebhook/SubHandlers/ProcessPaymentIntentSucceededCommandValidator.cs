using FluentValidation;

namespace Entitlements.Application.Commands.Billing.ProcessStripeWebhook.SubHandlers;

/// <summary>
/// Validator for ProcessPaymentIntentSucceededCommandValidator.
/// </summary>
public sealed class ProcessPaymentIntentSucceededCommandValidator : AbstractValidator<ProcessPaymentIntentSucceededCommand>
{
    public ProcessPaymentIntentSucceededCommandValidator()
    {
        // No validation rules necessary
    }
}
