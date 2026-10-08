using FluentValidation;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Validator for Enable2FACommandValidator.
/// </summary>
public sealed class Enable2FACommandValidator : AbstractValidator<Enable2FACommand>
{
    public Enable2FACommandValidator()
    {
            RuleFor(v => v.AdminId).NotEmpty();
        }
}
