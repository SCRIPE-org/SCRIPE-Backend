using FluentValidation;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Validator for Confirm2FACommand.
/// </summary>
public sealed class Confirm2FACommandValidator : AbstractValidator<Confirm2FACommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="Confirm2FACommandValidator"/> class.
    /// </summary>
    public Confirm2FACommandValidator()
    {
        RuleFor(v => v.AdminId).NotEmpty();
        RuleFor(v => v.Code).NotEmpty().MaximumLength(200);
    }
}
