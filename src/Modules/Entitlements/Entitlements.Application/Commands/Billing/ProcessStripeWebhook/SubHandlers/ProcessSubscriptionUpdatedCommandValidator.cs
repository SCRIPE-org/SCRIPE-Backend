using FluentValidation;

namespace Entitlements.Application.Commands.Billing.ProcessStripeWebhook.SubHandlers;

/// <summary>
/// Validator for ProcessSubscriptionUpdatedCommandValidator.
/// </summary>
public sealed class ProcessSubscriptionUpdatedCommandValidator : AbstractValidator<ProcessSubscriptionUpdatedCommand>
{
    public ProcessSubscriptionUpdatedCommandValidator()
    {
        // No validation rules necessary
    }
}
