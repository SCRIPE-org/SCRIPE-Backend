using FluentValidation;

namespace PartyKernel.Application.Commands;

/// <summary>
/// Validator for CreatePartyOrganizationCommandValidator.
/// </summary>
public sealed class CreatePartyOrganizationCommandValidator : AbstractValidator<CreatePartyOrganizationCommand>
{
    public CreatePartyOrganizationCommandValidator()
    {
            RuleFor(v => v.PartyId).NotEmpty();
            RuleFor(v => v.LegalName).NotEmpty().MaximumLength(200);
            RuleFor(v => v.TaxId).MaximumLength(200);
        }
}
