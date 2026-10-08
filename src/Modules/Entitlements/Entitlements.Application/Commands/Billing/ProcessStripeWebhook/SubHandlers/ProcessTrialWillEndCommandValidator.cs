using FluentValidation;

namespace Entitlements.Application.Commands.Billing.ProcessStripeWebhook.SubHandlers;

/// <summary>
/// Validator for ProcessTrialWillEndCommand.
/// </summary>
public sealed class ProcessTrialWillEndCommandValidator : AbstractValidator<ProcessTrialWillEndCommand>
{
    public ProcessTrialWillEndCommandValidator()
    {
            // Specific rules were not generated
    }
}
