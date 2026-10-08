using FluentValidation;

namespace Integrations.Application.Commands;

/// <summary>
/// Validator for RotateApiKeyCommandValidator.
/// </summary>
public sealed class RotateApiKeyCommandValidator : AbstractValidator<RotateApiKeyCommand>
{
    public RotateApiKeyCommandValidator()
    {
            RuleFor(v => v.KeyId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.TenantId).NotEmpty();
        }
}
