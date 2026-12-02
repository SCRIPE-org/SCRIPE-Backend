using FluentValidation;

namespace Identity.Application.Commands.UserGroup;

/// <summary>
/// Validator for DeleteUserGroupCommand.
/// </summary>
public sealed class DeleteUserGroupCommandValidator : AbstractValidator<DeleteUserGroupCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DeleteUserGroupCommandValidator"/> class.
    /// </summary>
    public DeleteUserGroupCommandValidator()
    {
        RuleFor(v => v.Id).NotEmpty();
    }
}
