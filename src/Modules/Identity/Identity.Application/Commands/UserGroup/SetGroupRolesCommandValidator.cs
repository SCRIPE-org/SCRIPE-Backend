using FluentValidation;

namespace Identity.Application.Commands.UserGroup;

/// <summary>
/// Validator for SetGroupRolesCommandValidator.
/// </summary>
public sealed class SetGroupRolesCommandValidator : AbstractValidator<SetGroupRolesCommand>
{
    public SetGroupRolesCommandValidator()
    {
            RuleFor(v => v.GroupId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.RoleIds).NotNull();
        }
}
