using FluentValidation;

namespace Contacts.Application.Commands;

/// <summary>
/// Validator for CreatePartyOrganizationCommand.
/// </summary>
public sealed class CreatePartyOrganizationCommandValidator
    : AbstractValidator<CreatePartyOrganizationCommand>
{
    public CreatePartyOrganizationCommandValidator()
    {
        RuleFor(v => v.ContactId).NotEmpty();
        RuleFor(v => v.LegalName).NotEmpty().MaximumLength(200);
    }
}
