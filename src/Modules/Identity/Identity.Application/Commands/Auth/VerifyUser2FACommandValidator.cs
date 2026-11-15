using FluentValidation;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Validator for VerifyUser2FACommand.
/// </summary>
public sealed class VerifyUser2FACommandValidator : AbstractValidator<VerifyUser2FACommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="VerifyUser2FACommandValidator"/> class.
    /// </summary>
    public VerifyUser2FACommandValidator()
    {
        RuleFor(v => v.Username).NotEmpty().MaximumLength(200);
        RuleFor(v => v.Password).NotEmpty().MaximumLength(200);
        RuleFor(v => v.Code).NotEmpty().MaximumLength(200);
    }
}
