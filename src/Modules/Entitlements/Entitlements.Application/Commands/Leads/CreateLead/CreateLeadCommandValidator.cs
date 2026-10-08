using FluentValidation;

namespace Entitlements.Application.Commands.Leads.CreateLead;

/// <summary>
/// Validator for CreateLeadCommandValidator.
/// </summary>
public sealed class CreateLeadCommandValidator : AbstractValidator<CreateLeadCommand>
{
    public CreateLeadCommandValidator()
    {
            RuleFor(v => v.CompanyName).NotEmpty().MaximumLength(200);
            RuleFor(v => v.ContactName).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Email).NotEmpty().MaximumLength(200);
            RuleFor(v => v.null).NotNull();
            RuleFor(v => v.null).NotNull();
            RuleFor(v => v.null).NotNull();
            RuleFor(v => v.null).NotNull();
            RuleFor(v => v.null).NotNull();
            RuleFor(v => v.null).NotNull();
            RuleFor(v => v.null).NotNull();
        }
}
