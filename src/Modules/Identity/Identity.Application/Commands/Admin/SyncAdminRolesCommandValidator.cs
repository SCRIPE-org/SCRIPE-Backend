using FluentValidation;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Validator for SyncAdminRolesCommand.
/// </summary>
public sealed class SyncAdminRolesCommandValidator : AbstractValidator<SyncAdminRolesCommand>
{
    public SyncAdminRolesCommandValidator()
    {
            RuleFor(v => v.AdminId).NotEmpty();
            RuleFor(v => v.Assignments).NotNull();
    }
}
