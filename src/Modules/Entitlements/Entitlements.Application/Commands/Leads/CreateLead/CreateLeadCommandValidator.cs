using FluentValidation;

namespace Entitlements.Application.Commands.Leads.CreateLead;

/// <summary>
/// Validator for CreateLeadCommand.
/// </summary>
public sealed class CreateLeadCommandValidator : AbstractValidator<CreateLeadCommand>
{
    public CreateLeadCommandValidator()
    {
            RuleFor(v => v.CompanyName).NotEmpty().MaximumLength(200);
            RuleFor(v => v.ContactName).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Email).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Phone).MaximumLength(200).When(v => v.Phone != null);
            RuleFor(v => v.EditionKey).MaximumLength(200).When(v => v.EditionKey != null);
            RuleFor(v => v.Message).MaximumLength(200).When(v => v.Message != null);
            RuleFor(v => v.Notes).MaximumLength(2000).When(v => v.Notes != null);
            RuleFor(v => v.BusinessType).MaximumLength(200).When(v => v.BusinessType != null);
            RuleFor(v => v.TeamSize).MaximumLength(200).When(v => v.TeamSize != null);
            RuleFor(v => v.PrimaryPriority).MaximumLength(200).When(v => v.PrimaryPriority != null);
    }
}
