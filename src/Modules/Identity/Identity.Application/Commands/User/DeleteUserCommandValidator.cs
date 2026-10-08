using FluentValidation;

namespace Identity.Application.Commands.User;

/// <summary>
/// Validator for DeleteUserCommand.
/// </summary>
public sealed class DeleteUserCommandValidator : AbstractValidator<DeleteUserCommand>
{
    public DeleteUserCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
    }
}
