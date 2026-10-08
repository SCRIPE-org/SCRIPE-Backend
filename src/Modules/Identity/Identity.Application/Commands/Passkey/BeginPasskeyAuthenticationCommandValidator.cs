using FluentValidation;

namespace Identity.Application.Commands.Passkey;

/// <summary>
/// Validator for BeginPasskeyAuthenticationCommandValidator.
/// </summary>
public sealed class BeginPasskeyAuthenticationCommandValidator : AbstractValidator<BeginPasskeyAuthenticationCommand>
{
    public BeginPasskeyAuthenticationCommandValidator()
    {
            RuleFor(v => v.Identifier).MaximumLength(200);
            RuleFor(v => v.TenantId).MaximumLength(200);
        }
}
