using FluentValidation;

namespace Entitlements.Application.Commands.Billing.ProcessStripeWebhook.SubHandlers;

/// <summary>
/// Validator for ProcessInvoicePaidCommandValidator.
/// </summary>
public sealed class ProcessInvoicePaidCommandValidator : AbstractValidator<ProcessInvoicePaidCommand>
{
    public ProcessInvoicePaidCommandValidator()
    {
        // No validation rules necessary
    }
}
