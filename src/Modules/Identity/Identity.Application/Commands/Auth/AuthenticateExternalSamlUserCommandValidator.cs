using FluentValidation;
using Identity.Application.Abstractions;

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
        // ExternalLogin.ProviderKey is stored in a 500-char column.
        RuleFor(v => v.Subject).NotEmpty().MaximumLength(500);
        // The e-mail is optional (some IdPs assert only an opaque NameID); it is required only for e-mail auto-linking,
        // which the handler skips when it is absent.
        RuleFor(v => v.Email).MaximumLength(200);
        RuleFor(v => v.Name).NotEmpty().MaximumLength(200);
        RuleFor(v => v.IpAddress).MaximumLength(200).When(v => v.IpAddress != null);
        RuleFor(v => v.Purpose).Must(ExternalAuthPurposes.IsValid);
        RuleFor(v => v.LinkAdminId)
            .NotNull()
            .NotEqual(Guid.Empty)
            .When(v => v.Purpose == ExternalAuthPurposes.Link);
    }
}
