using FluentValidation;

namespace Entitlements.Application.Commands.Billing.ProcessStripeWebhook.SubHandlers;

/// <summary>
/// Validator for ProcessChargeRefundedCommandValidator.
/// </summary>
public sealed class ProcessChargeRefundedCommandValidator : AbstractValidator<ProcessChargeRefundedCommand>
{
    public ProcessChargeRefundedCommandValidator()
    {
        // No validation rules necessary
    }
}
