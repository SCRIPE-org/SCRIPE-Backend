using FluentValidation;

namespace Integrations.Application.Commands;

/// <summary>
/// Validator for DeleteApiKeyCommandValidator.
/// </summary>
public sealed class DeleteApiKeyCommandValidator : AbstractValidator<DeleteApiKeyCommand>
{
    public DeleteApiKeyCommandValidator()
    {
            RuleFor(v => v.KeyId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.TenantId).NotEmpty();
        }
}
