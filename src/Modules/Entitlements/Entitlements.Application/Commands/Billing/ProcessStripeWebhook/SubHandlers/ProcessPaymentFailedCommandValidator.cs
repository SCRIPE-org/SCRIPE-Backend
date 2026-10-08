using FluentValidation;

namespace Entitlements.Application.Commands.Billing.ProcessStripeWebhook.SubHandlers;

/// <summary>
/// Validator for ProcessPaymentFailedCommandValidator.
/// </summary>
public sealed class ProcessPaymentFailedCommandValidator : AbstractValidator<ProcessPaymentFailedCommand>
{
    public ProcessPaymentFailedCommandValidator()
    {
        // No validation rules necessary
    }
}
