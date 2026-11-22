using Core.Application.Idempotency;
using FluentValidation;

namespace Identity.Application.Commands.Passkey;

/// <summary>
/// Validator for BeginPasskeyRegistrationCommand.
/// </summary>
public sealed class BeginPasskeyRegistrationCommandValidator
    : AbstractValidator<BeginPasskeyRegistrationCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="BeginPasskeyRegistrationCommandValidator"/> class.
    /// </summary>
    public BeginPasskeyRegistrationCommandValidator()
    {
        RuleFor(v => v.DeviceName).MaximumLength(200).When(v => v.DeviceName != null);
        RuleFor(v => v.Mode)
            .Must(m =>
                string.IsNullOrWhiteSpace(m)
                || m.Trim().ToLowerInvariant().Replace('_', '-')
                    is "platform"
                        or "hybrid"
                        or "cross-platform"
            )
            .WithMessage(
                "Passkey attachment mode must be 'platform', 'hybrid', or 'cross-platform'."
            )
            .When(v => v.Mode != null);
        RuleFor(v => v.IdempotencyKey).MaximumLength(IdempotencyConstants.MaxKeyLength);
    }
}
