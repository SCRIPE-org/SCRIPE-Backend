using FluentValidation;

namespace Entitlements.Application.Commands.Billing.ProcessStripeWebhook.SubHandlers;

/// <summary>
/// Validator for ProcessStripeCheckoutCompletedCommandValidator.
/// </summary>
public sealed class ProcessStripeCheckoutCompletedCommandValidator : AbstractValidator<ProcessStripeCheckoutCompletedCommand>
{
    public ProcessStripeCheckoutCompletedCommandValidator()
    {
        // No validation rules necessary for this internal or saga command
    }
}

