using FluentValidation;

namespace Contacts.Application.Commands;

/// <summary>
/// Validator for CreatePartyOrganizationCommand.
/// </summary>
public sealed class CreateOrganizationProfileCommandValidator
    : AbstractValidator<CreatePartyOrganizationCommand>
{
    public CreateOrganizationProfileCommandValidator()
    {
        RuleFor(v => v.ContactId).NotEmpty();
        RuleFor(v => v.LegalName).NotEmpty().MaximumLength(200);
    }
}
