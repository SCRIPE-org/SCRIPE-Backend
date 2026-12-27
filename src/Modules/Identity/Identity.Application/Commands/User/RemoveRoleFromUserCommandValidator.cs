using FluentValidation;

namespace Identity.Application.Commands.User;

/// <summary>
/// Validator for RemoveRoleFromUserCommand.
/// </summary>
public sealed class RemoveRoleFromUserCommandValidator
    : AbstractValidator<RemoveRoleFromUserCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="RemoveRoleFromUserCommandValidator"/> class.
    /// </summary>
    public RemoveRoleFromUserCommandValidator()
    {
        RuleFor(v => v.UserId).NotEmpty();
        RuleFor(v => v.RoleId).NotEmpty();
    }
}
