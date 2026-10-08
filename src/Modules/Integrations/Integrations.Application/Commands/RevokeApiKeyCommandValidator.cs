using FluentValidation;

namespace Integrations.Application.Commands;

/// <summary>
/// Validator for RevokeApiKeyCommand.
/// </summary>
public sealed class RevokeApiKeyCommandValidator : AbstractValidator<RevokeApiKeyCommand>
{
    public RevokeApiKeyCommandValidator()
    {
            RuleFor(v => v.TenantId).NotEmpty();
            RuleFor(v => v.KeyId).NotEmpty();
    }
}
