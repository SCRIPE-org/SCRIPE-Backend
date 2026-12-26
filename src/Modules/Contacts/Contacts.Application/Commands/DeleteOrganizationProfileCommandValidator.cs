using FluentValidation;

namespace Contacts.Application.Commands;

/// <summary>
/// Validator for DeleteOrganizationProfileCommand.
/// </summary>
public sealed class DeleteOrganizationProfileCommandValidator
    : AbstractValidator<DeleteOrganizationProfileCommand>
{
    public DeleteOrganizationProfileCommandValidator()
    {
        RuleFor(v => v.Id).NotEmpty();
    }
}
