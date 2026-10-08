using FluentValidation;

namespace CustomFields.Application.Commands;

/// <summary>
/// Validator for InitializeTenantEncryptionKeyCommandValidator.
/// </summary>
public sealed class InitializeTenantEncryptionKeyCommandValidator : AbstractValidator<InitializeTenantEncryptionKeyCommand>
{
    public InitializeTenantEncryptionKeyCommandValidator()
    {
            RuleFor(v => v.null).NotNull();
        }
}
