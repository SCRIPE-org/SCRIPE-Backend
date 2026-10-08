using FluentValidation;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Validator for Confirm2FACommandValidator.
/// </summary>
public sealed class Confirm2FACommandValidator : AbstractValidator<Confirm2FACommand>
{
    public Confirm2FACommandValidator()
    {
            RuleFor(v => v.AdminId).NotEmpty();
            RuleFor(v => v.Code).NotEmpty().MaximumLength(200);
        }
}
