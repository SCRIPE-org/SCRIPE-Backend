using FluentValidation;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Validator for ResendAccountSetupEmailCommandValidator.
/// </summary>
public sealed class ResendAccountSetupEmailCommandValidator : AbstractValidator<ResendAccountSetupEmailCommand>
{
    public ResendAccountSetupEmailCommandValidator()
    {
            RuleFor(v => v.ID).NotNull();
        }
}
