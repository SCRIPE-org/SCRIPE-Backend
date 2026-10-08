using FluentValidation;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Validator for AuthenticateExternalSamlUserCommandValidator.
/// </summary>
public sealed class AuthenticateExternalSamlUserCommandValidator : AbstractValidator<AuthenticateExternalSamlUserCommand>
{
    public AuthenticateExternalSamlUserCommandValidator()
    {
            RuleFor(v => v.ProviderId).NotEmpty();
            RuleFor(v => v.Subject).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Email).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Name).NotEmpty().MaximumLength(200);
            RuleFor(v => v.IpAddress).MaximumLength(200);
        }
}
