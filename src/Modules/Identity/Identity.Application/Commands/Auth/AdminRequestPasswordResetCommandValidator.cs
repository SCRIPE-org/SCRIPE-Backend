using FluentValidation;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Validator for AdminRequestPasswordResetCommand.
/// </summary>
public sealed class AdminRequestPasswordResetCommandValidator : AbstractValidator<AdminRequestPasswordResetCommand>
{
    public AdminRequestPasswordResetCommandValidator()
    {
            RuleFor(v => v.Email).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Method).NotEmpty().MaximumLength(200);
    }
}
