using FluentValidation;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Validator for ConfirmUser2FACommand.
/// </summary>
public sealed class ConfirmUser2FACommandValidator : AbstractValidator<ConfirmUser2FACommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ConfirmUser2FACommandValidator"/> class.
    /// </summary>
    public ConfirmUser2FACommandValidator()
    {
        RuleFor(v => v.UserId).NotEmpty();
        RuleFor(v => v.Code).NotEmpty().MaximumLength(200);
    }
}
