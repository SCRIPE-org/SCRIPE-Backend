using FluentValidation;

namespace Integrations.Application.Commands;

/// <summary>
/// Validator for RevokeApiKeyCommandValidator.
/// </summary>
public sealed class RevokeApiKeyCommandValidator : AbstractValidator<RevokeApiKeyCommand>
{
    public RevokeApiKeyCommandValidator()
    {
            RuleFor(v => v.TenantId).NotEmpty();
            RuleFor(v => v.KeyId).NotEmpty().MaximumLength(200);
        }
}
