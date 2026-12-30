using FluentValidation;

namespace Identity.Application.Commands.User;

/// <summary>
/// Validator for ImpersonateUserCommand.
/// </summary>
public sealed class ImpersonateUserCommandValidator : AbstractValidator<ImpersonateUserCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ImpersonateUserCommandValidator"/> class.
    /// </summary>
    public ImpersonateUserCommandValidator()
    {
        RuleFor(v => v.UserId).NotEmpty();
    }
}
