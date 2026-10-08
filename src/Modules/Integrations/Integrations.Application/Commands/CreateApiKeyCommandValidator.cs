using FluentValidation;

namespace Integrations.Application.Commands;

/// <summary>
/// Validator for CreateApiKeyCommand.
/// </summary>
public sealed class CreateApiKeyCommandValidator : AbstractValidator<CreateApiKeyCommand>
{
    public CreateApiKeyCommandValidator()
    {
            RuleFor(v => v.TenantId).NotEmpty();
            RuleFor(v => v.Name).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Scopes).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Description).MaximumLength(2000).When(v => v.Description != null);
            RuleFor(v => v.IpWhitelist).MaximumLength(200).When(v => v.IpWhitelist != null);
    }
}
