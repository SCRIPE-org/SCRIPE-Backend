using FluentValidation;

namespace Contacts.Application.Commands;

/// <summary>
/// Validator for CreateOrganizationProfileCommand.
/// </summary>
public sealed class CreateOrganizationProfileCommandValidator
    : AbstractValidator<CreateOrganizationProfileCommand>
{
    public CreateOrganizationProfileCommandValidator()
    {
        RuleFor(v => v.ContactId).NotEmpty();
        RuleFor(v => v.LegalName).NotEmpty().MaximumLength(200);
    }
}
