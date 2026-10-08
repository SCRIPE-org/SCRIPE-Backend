using FluentValidation;

namespace Entitlements.Application.Commands.Billing.ProcessStripeWebhook.SubHandlers;

/// <summary>
/// Validator for ProcessSubscriptionDeletedCommandValidator.
/// </summary>
public sealed class ProcessSubscriptionDeletedCommandValidator : AbstractValidator<ProcessSubscriptionDeletedCommand>
{
    public ProcessSubscriptionDeletedCommandValidator()
    {
        // No validation rules necessary
    }
}
