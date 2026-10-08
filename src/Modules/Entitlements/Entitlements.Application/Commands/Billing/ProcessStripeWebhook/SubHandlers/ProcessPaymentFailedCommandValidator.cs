using FluentValidation;

namespace Entitlements.Application.Commands.Billing.ProcessStripeWebhook.SubHandlers;

/// <summary>
/// Validator for ProcessPaymentFailedCommand.
/// </summary>
public sealed class ProcessPaymentFailedCommandValidator : AbstractValidator<ProcessPaymentFailedCommand>
{
    public ProcessPaymentFailedCommandValidator()
    {
            // Specific rules were not generated
    }
}
