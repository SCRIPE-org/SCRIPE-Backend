using FluentValidation;

namespace Finance.Application.Commands;

/// <summary>
/// Validator for IssueCustomerInvoiceCommand.
/// </summary>
public sealed class IssueCustomerInvoiceCommandValidator : AbstractValidator<IssueCustomerInvoiceCommand>
{
    public IssueCustomerInvoiceCommandValidator()
    {
            RuleFor(v => v.CustomerPartyId).NotEmpty();
            RuleFor(v => v.PayerPartyId).NotEmpty();
            RuleFor(v => v.CurrencyCode).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Source).MaximumLength(200).When(v => v.Source != null);
            RuleFor(v => v.SourceReference).MaximumLength(200).When(v => v.SourceReference != null);
            RuleFor(v => v.Lines).NotNull();
    }
}
