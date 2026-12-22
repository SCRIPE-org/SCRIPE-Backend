using FluentValidation;

namespace Identity.Application.Commands.User;

/// <summary>
/// Validator for SyncAdminRolesCommand.
/// </summary>
public sealed class SyncUserRolesCommandValidator : AbstractValidator<SyncUserRolesCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="SyncAdminRolesCommandValidator"/> class.
    /// </summary>
    public SyncUserRolesCommandValidator()
    {
        RuleFor(v => v.AdminId).NotEmpty();
        RuleFor(v => v.Assignments).NotNull();
    }
}
