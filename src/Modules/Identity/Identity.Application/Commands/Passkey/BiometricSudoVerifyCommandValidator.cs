using Core.Application.Idempotency;
using FluentValidation;

namespace Identity.Application.Commands.Passkey;

/// <summary>
/// Validator for BiometricSudoVerifyCommand.
/// Enforces WebAuthn Level 3 payload size bounds and idempotency key limits.
/// </summary>
public sealed class BiometricSudoVerifyCommandValidator
    : AbstractValidator<BiometricSudoVerifyCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="BiometricSudoVerifyCommandValidator"/> class.
    /// </summary>
    public BiometricSudoVerifyCommandValidator()
    {
        RuleFor(v => v.CredentialIdBase64).NotEmpty().MaximumLength(2048);
        RuleFor(v => v.AuthenticatorDataBase64).NotEmpty().MaximumLength(8192);
        RuleFor(v => v.ClientDataJsonBase64).NotEmpty().MaximumLength(32768);
        RuleFor(v => v.SignatureBase64).NotEmpty().MaximumLength(8192);
        RuleFor(v => v.IdempotencyKey).MaximumLength(IdempotencyConstants.MaxKeyLength);
    }
}
