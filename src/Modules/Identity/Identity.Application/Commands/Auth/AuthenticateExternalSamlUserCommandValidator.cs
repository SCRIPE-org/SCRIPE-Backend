using FluentValidation;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Validator for AuthenticateExternalSamlUserCommand.
/// </summary>
public sealed class AuthenticateExternalSamlUserCommandValidator
    : AbstractValidator<AuthenticateExternalSamlUserCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="AuthenticateExternalSamlUserCommandValidator"/> class.
    /// </summary>
    public AuthenticateExternalSamlUserCommandValidator()
    {
        RuleFor(v => v.ProviderId).NotEmpty();
        RuleFor(v => v.Subject).NotEmpty().MaximumLength(200);
        RuleFor(v => v.Email).NotEmpty().MaximumLength(200);
        RuleFor(v => v.Name).NotEmpty().MaximumLength(200);
        RuleFor(v => v.IpAddress).MaximumLength(200).When(v => v.IpAddress != null);
    }
}
