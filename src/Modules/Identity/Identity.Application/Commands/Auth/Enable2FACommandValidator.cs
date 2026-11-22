using FluentValidation;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Validator for Enable2FACommand.
/// </summary>
public sealed class Enable2FACommandValidator : AbstractValidator<Enable2FACommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="Enable2FACommandValidator"/> class.
    /// </summary>
    public Enable2FACommandValidator()
    {
        RuleFor(v => v.AdminId).NotEmpty();
    }
}
