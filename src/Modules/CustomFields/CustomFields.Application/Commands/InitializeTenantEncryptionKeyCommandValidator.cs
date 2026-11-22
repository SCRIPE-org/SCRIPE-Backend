using FluentValidation;

namespace CustomFields.Application.Commands;

/// <summary>
/// Validator for InitializeTenantEncryptionKeyCommand.
/// </summary>
public sealed class InitializeTenantEncryptionKeyCommandValidator
    : AbstractValidator<InitializeTenantEncryptionKeyCommand>
{
    public InitializeTenantEncryptionKeyCommandValidator()
    {
        RuleFor(v => v.TenantCode).MaximumLength(200).When(v => v.TenantCode != null);
    }
}
