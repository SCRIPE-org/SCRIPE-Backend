using FluentValidation;

namespace Identity.Application.Commands.UserGroup;

/// <summary>
/// Validator for DeleteUserGroupCommandValidator.
/// </summary>
public sealed class DeleteUserGroupCommandValidator : AbstractValidator<DeleteUserGroupCommand>
{
    public DeleteUserGroupCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty().MaximumLength(200);
            RuleFor(v => v.false).NotNull();
        }
}
