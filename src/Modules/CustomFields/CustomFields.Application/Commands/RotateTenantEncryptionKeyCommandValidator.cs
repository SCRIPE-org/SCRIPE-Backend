using FluentValidation;

namespace CustomFields.Application.Commands;

/// <summary>
/// Validator for RotateTenantEncryptionKeyCommandValidator.
/// </summary>
public sealed class RotateTenantEncryptionKeyCommandValidator : AbstractValidator<RotateTenantEncryptionKeyCommand>
{
    public RotateTenantEncryptionKeyCommandValidator()
    {
            RuleFor(v => v.null).NotNull();
            RuleFor(v => v.true).NotNull();
        }
}
