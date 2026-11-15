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
        RuleFor(v => v.IdempotencyKey).MaximumLength(IdempotencyConstants.MaxKeyLength);
    }
}
