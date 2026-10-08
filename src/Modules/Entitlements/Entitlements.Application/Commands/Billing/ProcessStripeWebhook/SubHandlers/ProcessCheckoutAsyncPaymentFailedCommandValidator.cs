using FluentValidation;

namespace Entitlements.Application.Commands.Billing.ProcessStripeWebhook.SubHandlers;

/// <summary>
/// Validator for ProcessCheckoutAsyncPaymentFailedCommand.
/// </summary>
public sealed class ProcessCheckoutAsyncPaymentFailedCommandValidator : AbstractValidator<ProcessCheckoutAsyncPaymentFailedCommand>
{
    public ProcessCheckoutAsyncPaymentFailedCommandValidator()
    {
            // Specific rules were not generated
    }
}
