using FluentValidation;

namespace Integrations.Application.Commands;

/// <summary>
/// Validator for DeleteApiKeyCommand.
/// </summary>
public sealed class DeleteApiKeyCommandValidator : AbstractValidator<DeleteApiKeyCommand>
{
    public DeleteApiKeyCommandValidator()
    {
            RuleFor(v => v.KeyId).NotEmpty();
            RuleFor(v => v.TenantId).NotEmpty();
    }
}
