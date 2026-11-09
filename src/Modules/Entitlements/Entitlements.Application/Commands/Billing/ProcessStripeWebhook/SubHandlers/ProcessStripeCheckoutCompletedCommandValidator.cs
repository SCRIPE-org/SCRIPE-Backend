using FluentValidation;

namespace Entitlements.Application.Commands.Billing.ProcessStripeWebhook.SubHandlers;

/// <summary>
/// Validator for ProcessStripeCheckoutCompletedCommand.
/// </summary>
public sealed class ProcessStripeCheckoutCompletedCommandValidator
    : AbstractValidator<ProcessStripeCheckoutCompletedCommand>
{
    public ProcessStripeCheckoutCompletedCommandValidator()
    {
        // Specific rules were not generated
    }
}
