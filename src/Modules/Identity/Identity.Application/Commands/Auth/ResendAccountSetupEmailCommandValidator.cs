using FluentValidation;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Validator for ResendAccountSetupEmailCommand.
/// </summary>
public sealed class ResendAccountSetupEmailCommandValidator : AbstractValidator<ResendAccountSetupEmailCommand>
{
    public ResendAccountSetupEmailCommandValidator()
    {
            RuleFor(v => v.AdminId).NotEmpty();
    }
}
