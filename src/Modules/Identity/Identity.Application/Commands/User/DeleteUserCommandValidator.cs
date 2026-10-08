using FluentValidation;

namespace Identity.Application.Commands.User;

/// <summary>
/// Validator for DeleteUserCommandValidator.
/// </summary>
public sealed class DeleteUserCommandValidator : AbstractValidator<DeleteUserCommand>
{
    public DeleteUserCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty().MaximumLength(200);
        }
}
