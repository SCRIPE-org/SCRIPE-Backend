using FluentValidation;

namespace Identity.Application.Commands.Passkey;

/// <summary>
/// Validator for CompletePasskeyRegistrationCommand.
/// </summary>
public sealed class CompletePasskeyRegistrationCommandValidator : AbstractValidator<CompletePasskeyRegistrationCommand>
{
    public CompletePasskeyRegistrationCommandValidator()
    {
            RuleFor(v => v.AttestationObjectBase64).NotEmpty().MaximumLength(200);
            RuleFor(v => v.ClientDataJsonBase64).NotEmpty().MaximumLength(200);
            RuleFor(v => v.DeviceName).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Transports).MaximumLength(200).When(v => v.Transports != null);
    }
}
