using Core.Application.Idempotency;
using FluentValidation;

namespace Identity.Application.Commands.Passkey;

/// <summary>
/// Validator for VerifyPasskeyAuthenticationCommand.
/// Enforces realistic WebAuthn Level 3 payload size bounds and idempotency key limits.
/// </summary>
public sealed class VerifyPasskeyAuthenticationCommandValidator
    : AbstractValidator<VerifyPasskeyAuthenticationCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="VerifyPasskeyAuthenticationCommandValidator"/> class.
    /// </summary>
    public VerifyPasskeyAuthenticationCommandValidator()
    {
        RuleFor(v => v.CredentialIdBase64).NotEmpty().MaximumLength(2048);
        RuleFor(v => v.AuthenticatorDataBase64).NotEmpty().MaximumLength(8192);
        RuleFor(v => v.ClientDataJsonBase64).NotEmpty().MaximumLength(32768);
        RuleFor(v => v.SignatureBase64).NotEmpty().MaximumLength(8192);
        RuleFor(v => v.UserHandleBase64).MaximumLength(2048).When(v => v.UserHandleBase64 != null);
        RuleFor(v => v.TenantId).MaximumLength(128).When(v => v.TenantId != null);
        RuleFor(v => v.DeviceInfo).MaximumLength(512).When(v => v.DeviceInfo != null);
        RuleFor(v => v.IpAddress).MaximumLength(128).When(v => v.IpAddress != null);
        RuleFor(v => v.IdempotencyKey).MaximumLength(IdempotencyConstants.MaxKeyLength);
    }
}
