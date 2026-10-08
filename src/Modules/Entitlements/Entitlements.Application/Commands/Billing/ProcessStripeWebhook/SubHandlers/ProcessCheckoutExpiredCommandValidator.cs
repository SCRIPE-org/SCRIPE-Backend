using FluentValidation;

namespace Entitlements.Application.Commands.Billing.ProcessStripeWebhook.SubHandlers;

/// <summary>
/// Validator for ProcessCheckoutExpiredCommandValidator.
/// </summary>
public sealed class ProcessCheckoutExpiredCommandValidator : AbstractValidator<ProcessCheckoutExpiredCommand>
{
    public ProcessCheckoutExpiredCommandValidator()
    {
        // No validation rules necessary
    }
}
