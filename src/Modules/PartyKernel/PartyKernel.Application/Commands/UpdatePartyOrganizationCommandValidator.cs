using FluentValidation;

namespace PartyKernel.Application.Commands;

/// <summary>
/// Validator for UpdatePartyOrganizationCommandValidator.
/// </summary>
public sealed class UpdatePartyOrganizationCommandValidator : AbstractValidator<UpdatePartyOrganizationCommand>
{
    public UpdatePartyOrganizationCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty().MaximumLength(200);
            RuleFor(v => v.PartyId).NotEmpty();
            RuleFor(v => v.LegalName).NotEmpty().MaximumLength(200);
            RuleFor(v => v.TaxId).MaximumLength(200);
            // RowVersion is commonly required for updates
            // RuleFor(v => v.RowVersion).NotEmpty();
        }
}
