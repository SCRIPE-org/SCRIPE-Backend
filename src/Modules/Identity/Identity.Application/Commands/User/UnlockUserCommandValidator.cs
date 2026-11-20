using FluentValidation;

namespace Identity.Application.Commands.User;

/// <summary>
/// Validator for UnlockUserCommand.
/// </summary>
public sealed class UnlockUserCommandValidator : AbstractValidator<UnlockUserCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="UnlockUserCommandValidator"/> class.
    /// </summary>
    public UnlockUserCommandValidator()
    {
        RuleFor(v => v.Id).NotEmpty();
    }
}
