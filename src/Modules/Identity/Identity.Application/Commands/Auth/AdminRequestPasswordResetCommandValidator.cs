using FluentValidation;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Validator for AdminRequestPasswordResetCommandValidator.
/// </summary>
public sealed class AdminRequestPasswordResetCommandValidator : AbstractValidator<AdminRequestPasswordResetCommand>
{
    public AdminRequestPasswordResetCommandValidator()
    {
            RuleFor(v => v.Email).NotEmpty().MaximumLength(200);
            RuleFor(v => v.null).NotNull();
            RuleFor(v => v."otp").NotNull();
        }
}
