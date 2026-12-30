using FluentValidation;

namespace Identity.Application.Commands.User;

/// <summary>
/// Validator for SyncUserRolesCommand.
/// </summary>
public sealed class SyncUserRolesCommandValidator : AbstractValidator<SyncUserRolesCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="SyncUserRolesCommandValidator"/> class.
    /// </summary>
    public SyncUserRolesCommandValidator()
    {
        RuleFor(v => v.UserId).NotEmpty();
        RuleFor(v => v.Assignments).NotNull();
    }
}
