using FluentValidation;

namespace Entitlements.Application.Commands.Billing.ProcessStripeWebhook.SubHandlers;

/// <summary>
/// Validator for ProcessChargeRefundedCommand.
/// </summary>
public sealed class ProcessChargeRefundedCommandValidator
    : AbstractValidator<ProcessChargeRefundedCommand>
{
    public ProcessChargeRefundedCommandValidator()
    {
        // Specific rules were not generated
    }
}
