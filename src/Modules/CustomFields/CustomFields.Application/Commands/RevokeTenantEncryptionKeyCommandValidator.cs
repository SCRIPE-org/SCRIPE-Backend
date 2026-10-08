using FluentValidation;

namespace CustomFields.Application.Commands;

/// <summary>
/// Validator for RevokeTenantEncryptionKeyCommandValidator.
/// </summary>
public sealed class RevokeTenantEncryptionKeyCommandValidator : AbstractValidator<RevokeTenantEncryptionKeyCommand>
{
    public RevokeTenantEncryptionKeyCommandValidator()
    {
            RuleFor(v => v.null).NotNull();
            RuleFor(v => v.null).NotNull();
        }
}
