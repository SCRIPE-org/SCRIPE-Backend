using FluentValidation;

namespace Entitlements.Application.Commands.Billing.ProcessStripeWebhook.SubHandlers;

/// <summary>
/// Validator for ProcessSubscriptionUpdatedCommand.
/// </summary>
public sealed class ProcessSubscriptionUpdatedCommandValidator
    : AbstractValidator<ProcessSubscriptionUpdatedCommand>
{
    public ProcessSubscriptionUpdatedCommandValidator()
    {
        // Specific rules were not generated
    }
}
