using Core.Application.Idempotency;
using FluentValidation;

namespace Identity.Application.Commands.Passkey;

/// <summary>
/// Validator for BeginPasskeyAuthenticationCommand.
/// </summary>
public sealed class BeginPasskeyAuthenticationCommandValidator
    : AbstractValidator<BeginPasskeyAuthenticationCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="BeginPasskeyAuthenticationCommandValidator"/> class.
    /// </summary>
    public BeginPasskeyAuthenticationCommandValidator()
    {
        RuleFor(v => v.Identifier).MaximumLength(256).When(v => v.Identifier != null);
        RuleFor(v => v.TenantId).MaximumLength(128).When(v => v.TenantId != null);
        RuleFor(v => v.IdempotencyKey).MaximumLength(IdempotencyConstants.MaxKeyLength);
    }
}
