using FluentValidation;

namespace Identity.Application.Commands.User;

/// <summary>
/// Validator for UnlockUserCommandValidator.
/// </summary>
public sealed class UnlockUserCommandValidator : AbstractValidator<UnlockUserCommand>
{
    public UnlockUserCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty().MaximumLength(200);
        }
}
