using FluentValidation;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Validator for ConfirmUser2FACommandValidator.
/// </summary>
public sealed class ConfirmUser2FACommandValidator : AbstractValidator<ConfirmUser2FACommand>
{
    public ConfirmUser2FACommandValidator()
    {
            RuleFor(v => v.UserId).NotEmpty();
            RuleFor(v => v.Code).NotEmpty().MaximumLength(200);
        }
}
