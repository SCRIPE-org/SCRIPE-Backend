using FluentValidation;

namespace Finance.Application.Commands;

/// <summary>
/// Validator for IssueCustomerInvoiceCommandValidator.
/// </summary>
public sealed class IssueCustomerInvoiceCommandValidator : AbstractValidator<IssueCustomerInvoiceCommand>
{
    public IssueCustomerInvoiceCommandValidator()
    {
            RuleFor(v => v.CustomerPartyId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.PayerPartyId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.ReservationId).MaximumLength(200);
            RuleFor(v => v.PriceSnapshotId).MaximumLength(200);
            RuleFor(v => v.SchedulableResourceId).MaximumLength(200);
            RuleFor(v => v.FacilityResourceProfileId).MaximumLength(200);
            RuleFor(v => v.CurrencyCode).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Source).MaximumLength(200);
            RuleFor(v => v.SourceReference).MaximumLength(200);
            RuleFor(v => v.Lines).NotNull();
        }
}
