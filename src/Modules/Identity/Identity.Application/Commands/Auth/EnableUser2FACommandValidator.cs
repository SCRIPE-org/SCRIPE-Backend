using FluentValidation;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Validator for EnableUser2FACommand.
/// </summary>
public sealed class EnableUser2FACommandValidator : AbstractValidator<EnableUser2FACommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="EnableUser2FACommandValidator"/> class.
    /// </summary>
    public EnableUser2FACommandValidator()
    {
        RuleFor(v => v.UserId).NotEmpty();
    }
}
