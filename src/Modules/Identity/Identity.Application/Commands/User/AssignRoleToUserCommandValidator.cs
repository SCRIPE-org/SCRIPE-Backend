using FluentValidation;

namespace Identity.Application.Commands.User;

/// <summary>
/// Validator for AssignRoleToUserCommand.
/// </summary>
public sealed class AssignRoleToUserCommandValidator : AbstractValidator<AssignRoleToUserCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="AssignRoleToUserCommandValidator"/> class.
    /// </summary>
    public AssignRoleToUserCommandValidator()
    {
        RuleFor(v => v.UserId).NotEmpty();
        RuleFor(v => v.RoleId).NotEmpty();
    }
}
