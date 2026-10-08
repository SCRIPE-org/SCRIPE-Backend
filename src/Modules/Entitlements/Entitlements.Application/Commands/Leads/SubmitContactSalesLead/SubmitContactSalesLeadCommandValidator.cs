using FluentValidation;

namespace Entitlements.Application.Commands.Leads.SubmitContactSalesLead;

/// <summary>
/// Validator for SubmitContactSalesLeadCommand.
/// </summary>
public sealed class SubmitContactSalesLeadCommandValidator : AbstractValidator<SubmitContactSalesLeadCommand>
{
    public SubmitContactSalesLeadCommandValidator()
    {
            RuleFor(v => v.CompanyName).NotEmpty().MaximumLength(200);
            RuleFor(v => v.ContactName).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Email).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Phone).MaximumLength(200).When(v => v.Phone != null);
            RuleFor(v => v.EditionKey).MaximumLength(200).When(v => v.EditionKey != null);
            RuleFor(v => v.Message).MaximumLength(200).When(v => v.Message != null);
    }
}
