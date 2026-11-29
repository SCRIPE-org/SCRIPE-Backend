using FluentValidation;

namespace Entitlements.Application.Commands.Billing.ProcessStripeWebhook.SubHandlers;

/// <summary>
/// Validator for ProcessInvoicePaidCommand.
/// </summary>
public sealed class ProcessInvoicePaidCommandValidator
    : AbstractValidator<ProcessInvoicePaidCommand>
{
    public ProcessInvoicePaidCommandValidator()
    {
        // Specific rules were not generated
    }
}
