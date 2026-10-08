using FluentValidation;

namespace Entitlements.Application.Commands.SignupContent.SetSignupContentMode;

/// <summary>
/// Validator for SetSignupContentModeCommandValidator.
/// </summary>
public sealed class SetSignupContentModeCommandValidator : AbstractValidator<SetSignupContentModeCommand>
{
    public SetSignupContentModeCommandValidator()
    {
            RuleFor(v => v.Mode).NotEmpty().MaximumLength(200);
        }
}
