using FluentValidation;

namespace Contacts.Application.Commands;

/// <summary>
/// Validator for DeletePartyRoleCommand.
/// </summary>
public sealed class DeleteContactRoleCommandValidator : AbstractValidator<DeletePartyRoleCommand>
{
    public DeleteContactRoleCommandValidator()
    {
        RuleFor(v => v.Id).NotEmpty();
    }
}
