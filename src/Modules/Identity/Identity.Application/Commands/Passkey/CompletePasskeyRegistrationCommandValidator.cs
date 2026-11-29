using Core.Application.Idempotency;
using FluentValidation;

namespace Identity.Application.Commands.Passkey;

/// <summary>
/// Validator for CompletePasskeyRegistrationCommand.
/// Enforces realistic WebAuthn Level 3 payload size bounds and idempotency key limits.
/// </summary>
public sealed class CompletePasskeyRegistrationCommandValidator
    : AbstractValidator<CompletePasskeyRegistrationCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="CompletePasskeyRegistrationCommandValidator"/> class.
    /// </summary>
    public CompletePasskeyRegistrationCommandValidator()
    {
        RuleFor(v => v.AttestationObjectBase64).NotEmpty().MaximumLength(65536);
        RuleFor(v => v.ClientDataJsonBase64).NotEmpty().MaximumLength(32768);
        RuleFor(v => v.DeviceName).NotEmpty().MaximumLength(200);
        RuleFor(v => v.Transports)
            .Must(list => list!.Count <= 16 && list.All(t => t != null && t.Length <= 32))
            .WithMessage("Transports may include at most 16 valid entries.")
            .When(v => v.Transports != null);
        RuleFor(v => v.ChallengeToken).MaximumLength(128).When(v => v.ChallengeToken != null);
        RuleFor(v => v.CredentialIdBase64)
            .MaximumLength(2048)
            .When(v => v.CredentialIdBase64 != null);
        RuleFor(v => v.IdempotencyKey).MaximumLength(IdempotencyConstants.MaxKeyLength);
    }
}
