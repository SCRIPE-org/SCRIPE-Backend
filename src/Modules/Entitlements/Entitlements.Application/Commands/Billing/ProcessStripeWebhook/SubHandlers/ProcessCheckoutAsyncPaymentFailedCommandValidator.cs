using FluentValidation;

namespace Entitlements.Application.Commands.Billing.ProcessStripeWebhook.SubHandlers;

/// <summary>
/// Validator for ProcessCheckoutAsyncPaymentFailedCommandValidator.
/// </summary>
public sealed class ProcessCheckoutAsyncPaymentFailedCommandValidator : AbstractValidator<ProcessCheckoutAsyncPaymentFailedCommand>
{
    public ProcessCheckoutAsyncPaymentFailedCommandValidator()
    {
        // No validation rules necessary
    }
}
