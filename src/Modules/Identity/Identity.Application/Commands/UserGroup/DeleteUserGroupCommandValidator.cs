using FluentValidation;

namespace Identity.Application.Commands.UserGroup;

/// <summary>
/// Validator for DeleteUserGroupCommand.
/// </summary>
public sealed class DeleteUserGroupCommandValidator : AbstractValidator<DeleteUserGroupCommand>
{
    public DeleteUserGroupCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
    }
}
