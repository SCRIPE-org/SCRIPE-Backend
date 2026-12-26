using FluentValidation;

namespace Contacts.Application.Commands;

/// <summary>
/// Validator for DeletePartyOrganizationCommand.
/// </summary>
public sealed class DeleteOrganizationProfileCommandValidator
    : AbstractValidator<DeletePartyOrganizationCommand>
{
    public DeleteOrganizationProfileCommandValidator()
    {
        RuleFor(v => v.Id).NotEmpty();
    }
}
