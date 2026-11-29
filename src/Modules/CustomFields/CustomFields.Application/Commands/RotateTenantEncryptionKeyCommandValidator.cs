using FluentValidation;

namespace CustomFields.Application.Commands;

/// <summary>
/// Validator for RotateTenantEncryptionKeyCommand.
/// </summary>
public sealed class RotateTenantEncryptionKeyCommandValidator
    : AbstractValidator<RotateTenantEncryptionKeyCommand>
{
    public RotateTenantEncryptionKeyCommandValidator()
    {
        RuleFor(v => v.TenantCode).MaximumLength(200).When(v => v.TenantCode != null);
    }
}
