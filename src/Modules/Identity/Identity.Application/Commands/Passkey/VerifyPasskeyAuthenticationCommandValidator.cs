using FluentValidation;

namespace Identity.Application.Commands.Passkey;

/// <summary>
/// Validator for VerifyPasskeyAuthenticationCommandValidator.
/// </summary>
public sealed class VerifyPasskeyAuthenticationCommandValidator : AbstractValidator<VerifyPasskeyAuthenticationCommand>
{
    public VerifyPasskeyAuthenticationCommandValidator()
    {
            RuleFor(v => v.CredentialIdBase64).NotEmpty().MaximumLength(200);
            RuleFor(v => v.AuthenticatorDataBase64).NotEmpty().MaximumLength(200);
            RuleFor(v => v.ClientDataJsonBase64).NotEmpty().MaximumLength(200);
            RuleFor(v => v.SignatureBase64).NotEmpty().MaximumLength(200);
            RuleFor(v => v.keys).NotNull();
        }
}
