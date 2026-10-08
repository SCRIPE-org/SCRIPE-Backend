using FluentValidation;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Validator for DisableUser2FACommand.
/// </summary>
public sealed class DisableUser2FACommandValidator : AbstractValidator<DisableUser2FACommand>
{
    public DisableUser2FACommandValidator()
    {
            RuleFor(v => v.UserId).NotEmpty();
            RuleFor(v => v.Password).NotEmpty().MaximumLength(200);
    }
}
