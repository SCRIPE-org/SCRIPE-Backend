using FluentValidation;

namespace Integrations.Application.Commands;

/// <summary>
/// Validator for RotateApiKeyCommand.
/// </summary>
public sealed class RotateApiKeyCommandValidator : AbstractValidator<RotateApiKeyCommand>
{
    public RotateApiKeyCommandValidator()
    {
            RuleFor(v => v.KeyId).NotEmpty();
            RuleFor(v => v.TenantId).NotEmpty();
    }
}
