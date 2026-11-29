using FluentValidation;

namespace Entitlements.Application.Commands.Billing.ProcessStripeWebhook.SubHandlers;

/// <summary>
/// Validator for ProcessCheckoutExpiredCommand.
/// </summary>
public sealed class ProcessCheckoutExpiredCommandValidator
    : AbstractValidator<ProcessCheckoutExpiredCommand>
{
    public ProcessCheckoutExpiredCommandValidator()
    {
        // Specific rules were not generated
    }
}
