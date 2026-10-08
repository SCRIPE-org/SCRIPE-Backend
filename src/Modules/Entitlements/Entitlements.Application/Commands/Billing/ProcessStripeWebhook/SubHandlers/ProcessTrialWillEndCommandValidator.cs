using FluentValidation;

namespace Entitlements.Application.Commands.Billing.ProcessStripeWebhook.SubHandlers;

/// <summary>
/// Validator for ProcessTrialWillEndCommandValidator.
/// </summary>
public sealed class ProcessTrialWillEndCommandValidator : AbstractValidator<ProcessTrialWillEndCommand>
{
    public ProcessTrialWillEndCommandValidator()
    {
        // No validation rules necessary
    }
}
