using FluentValidation;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Validator for SyncAdminRolesCommand.
/// </summary>
public sealed class SyncAdminRolesCommandValidator : AbstractValidator<SyncAdminRolesCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="SyncAdminRolesCommandValidator"/> class.
    /// </summary>
    public SyncAdminRolesCommandValidator()
    {
        RuleFor(v => v.AdminId).NotEmpty();
        RuleFor(v => v.Assignments).NotNull();
    }
}
