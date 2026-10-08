using FluentValidation;

namespace CustomFields.Application.Commands;

/// <summary>
/// Validator for RevokeTenantEncryptionKeyCommand.
/// </summary>
public sealed class RevokeTenantEncryptionKeyCommandValidator : AbstractValidator<RevokeTenantEncryptionKeyCommand>
{
    public RevokeTenantEncryptionKeyCommandValidator()
    {
            RuleFor(v => v.TenantCode).MaximumLength(200).When(v => v.TenantCode != null);
            RuleFor(v => v.Reason).MaximumLength(200).When(v => v.Reason != null);
    }
}
