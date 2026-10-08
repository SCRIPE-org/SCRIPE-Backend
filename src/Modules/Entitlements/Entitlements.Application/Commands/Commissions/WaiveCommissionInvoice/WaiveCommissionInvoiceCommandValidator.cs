using FluentValidation;

namespace Entitlements.Application.Commands.Commissions.WaiveCommissionInvoice;

/// <summary>
/// Validator for WaiveCommissionInvoiceCommandValidator.
/// </summary>
public sealed class WaiveCommissionInvoiceCommandValidator : AbstractValidator<WaiveCommissionInvoiceCommand>
{
    public WaiveCommissionInvoiceCommandValidator()
    {
            RuleFor(v => v.InvoiceId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Reason).NotEmpty().MaximumLength(200);
        }
}
