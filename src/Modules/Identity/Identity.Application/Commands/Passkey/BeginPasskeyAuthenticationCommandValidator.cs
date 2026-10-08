using FluentValidation;

namespace Identity.Application.Commands.Passkey;

/// <summary>
/// Validator for BeginPasskeyAuthenticationCommand.
/// </summary>
public sealed class BeginPasskeyAuthenticationCommandValidator : AbstractValidator<BeginPasskeyAuthenticationCommand>
{
    public BeginPasskeyAuthenticationCommandValidator()
    {
            // Specific rules were not generated
    }
}
