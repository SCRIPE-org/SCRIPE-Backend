using FluentValidation;

namespace Entitlements.Application.Commands.Billing.ProcessStripeWebhook.SubHandlers;

/// <summary>
/// Validator for ProcessSubscriptionDeletedCommand.
/// </summary>
public sealed class ProcessSubscriptionDeletedCommandValidator
    : AbstractValidator<ProcessSubscriptionDeletedCommand>
{
    public ProcessSubscriptionDeletedCommandValidator()
    {
        // Specific rules were not generated
    }
}
