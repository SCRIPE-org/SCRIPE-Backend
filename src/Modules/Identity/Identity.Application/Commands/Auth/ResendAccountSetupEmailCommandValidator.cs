using FluentValidation;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Validator for ResendAccountSetupEmailCommand.
/// </summary>
public sealed class ResendAccountSetupEmailCommandValidator
    : AbstractValidator<ResendAccountSetupEmailCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ResendAccountSetupEmailCommandValidator"/> class.
    /// </summary>
    public ResendAccountSetupEmailCommandValidator()
    {
        RuleFor(v => v.AdminId).NotEmpty();
    }
}
