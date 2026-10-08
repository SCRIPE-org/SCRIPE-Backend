using FluentValidation;

namespace Identity.Application.Commands.Role;

/// <summary>
/// Validator for DeleteRoleCommand.
/// </summary>
public sealed class DeleteRoleCommandValidator : AbstractValidator<DeleteRoleCommand>
{
    public DeleteRoleCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
    }
}
