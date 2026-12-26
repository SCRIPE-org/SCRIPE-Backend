using FluentValidation;

namespace Contacts.Application.Commands;

/// <summary>
/// Validator for DeleteContactRoleCommand.
/// </summary>
public sealed class DeleteContactRoleCommandValidator : AbstractValidator<DeleteContactRoleCommand>
{
    public DeleteContactRoleCommandValidator()
    {
        RuleFor(v => v.Id).NotEmpty();
    }
}
