using FluentValidation;

namespace PartyKernel.Application.Commands;

/// <summary>
/// Validator for CreatePartyOrganizationCommand.
/// </summary>
public sealed class CreatePartyOrganizationCommandValidator : AbstractValidator<CreatePartyOrganizationCommand>
{
    public CreatePartyOrganizationCommandValidator()
    {
            RuleFor(v => v.PartyId).NotEmpty();
            RuleFor(v => v.LegalName).NotEmpty().MaximumLength(200);
    }
}
