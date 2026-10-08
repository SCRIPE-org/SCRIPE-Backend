using FluentValidation;

namespace Identity.Application.Commands.Role;

/// <summary>
/// Validator for DeleteRoleCommandValidator.
/// </summary>
public sealed class DeleteRoleCommandValidator : AbstractValidator<DeleteRoleCommand>
{
    public DeleteRoleCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty().MaximumLength(200);
            RuleFor(v => v.null).NotNull();
        }
}
