using FluentValidation;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Validator for EnableUser2FACommandValidator.
/// </summary>
public sealed class EnableUser2FACommandValidator : AbstractValidator<EnableUser2FACommand>
{
    public EnableUser2FACommandValidator()
    {
            RuleFor(v => v.UserId).NotEmpty();
        }
}
