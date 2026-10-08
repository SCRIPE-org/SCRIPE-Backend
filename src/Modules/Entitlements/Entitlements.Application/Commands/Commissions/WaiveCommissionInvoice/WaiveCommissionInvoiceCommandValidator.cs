using FluentValidation;

namespace Entitlements.Application.Commands.Commissions.WaiveCommissionInvoice;

/// <summary>
/// Validator for WaiveCommissionInvoiceCommand.
/// </summary>
public sealed class WaiveCommissionInvoiceCommandValidator : AbstractValidator<WaiveCommissionInvoiceCommand>
{
    public WaiveCommissionInvoiceCommandValidator()
    {
            RuleFor(v => v.InvoiceId).NotEmpty();
            RuleFor(v => v.Reason).NotEmpty().MaximumLength(200);
    }
}
