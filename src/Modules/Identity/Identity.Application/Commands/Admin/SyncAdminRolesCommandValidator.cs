using FluentValidation;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Validator for SyncAdminRolesCommandValidator.
/// </summary>
public sealed class SyncAdminRolesCommandValidator : AbstractValidator<SyncAdminRolesCommand>
{
    public SyncAdminRolesCommandValidator()
    {
            RuleFor(v => v.AdminId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Assignments).NotNull();
            RuleFor(v => v.null).NotNull();
        }
}
