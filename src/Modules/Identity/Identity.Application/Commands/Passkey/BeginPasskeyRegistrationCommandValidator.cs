using FluentValidation;

namespace Identity.Application.Commands.Passkey;

/// <summary>
/// Validator for BeginPasskeyRegistrationCommandValidator.
/// </summary>
public sealed class BeginPasskeyRegistrationCommandValidator : AbstractValidator<BeginPasskeyRegistrationCommand>
{
    public BeginPasskeyRegistrationCommandValidator()
    {
            RuleFor(v => v.null).NotNull();
        }
}
