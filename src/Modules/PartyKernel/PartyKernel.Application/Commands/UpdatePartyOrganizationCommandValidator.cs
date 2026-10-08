using FluentValidation;

namespace PartyKernel.Application.Commands;

/// <summary>
/// Validator for UpdatePartyOrganizationCommand.
/// </summary>
public sealed class UpdatePartyOrganizationCommandValidator : AbstractValidator<UpdatePartyOrganizationCommand>
{
    public UpdatePartyOrganizationCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
            RuleFor(v => v.PartyId).NotEmpty();
            RuleFor(v => v.LegalName).NotEmpty().MaximumLength(200);
    }
}
