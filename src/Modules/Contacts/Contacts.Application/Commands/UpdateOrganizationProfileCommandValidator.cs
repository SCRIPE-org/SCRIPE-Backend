using FluentValidation;

namespace Contacts.Application.Commands;

/// <summary>
/// Validator for UpdatePartyOrganizationCommand.
/// </summary>
public sealed class UpdateOrganizationProfileCommandValidator
    : AbstractValidator<UpdatePartyOrganizationCommand>
{
    public UpdateOrganizationProfileCommandValidator()
    {
        RuleFor(v => v.Id).NotEmpty();
        RuleFor(v => v.ContactId).NotEmpty();
        RuleFor(v => v.LegalName).NotEmpty().MaximumLength(200);
    }
}
