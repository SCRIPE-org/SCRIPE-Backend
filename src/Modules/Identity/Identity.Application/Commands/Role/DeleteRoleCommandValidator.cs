using FluentValidation;

namespace Identity.Application.Commands.Role;

/// <summary>
/// Validator for DeleteRoleCommand.
/// </summary>
public sealed class DeleteRoleCommandValidator : AbstractValidator<DeleteRoleCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DeleteRoleCommandValidator"/> class.
    /// </summary>
    public DeleteRoleCommandValidator()
    {
        RuleFor(v => v.Id).NotEmpty();
    }
}
