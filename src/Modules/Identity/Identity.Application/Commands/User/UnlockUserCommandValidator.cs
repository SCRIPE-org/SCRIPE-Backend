using FluentValidation;

namespace Identity.Application.Commands.User;

/// <summary>
/// Validator for UnlockUserCommand.
/// </summary>
public sealed class UnlockUserCommandValidator : AbstractValidator<UnlockUserCommand>
{
    public UnlockUserCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
    }
}
