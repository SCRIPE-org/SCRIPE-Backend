using FluentValidation;

namespace Integrations.Application.Commands;

/// <summary>
/// Validator for UpdateApiKeyCommand.
/// </summary>
public sealed class UpdateApiKeyCommandValidator : AbstractValidator<UpdateApiKeyCommand>
{
    public UpdateApiKeyCommandValidator()
    {
            RuleFor(v => v.KeyId).NotEmpty();
            RuleFor(v => v.TenantId).NotEmpty();
            RuleFor(v => v.Name).MaximumLength(200).When(v => v.Name != null);
            RuleFor(v => v.Description).MaximumLength(2000).When(v => v.Description != null);
            RuleFor(v => v.Scopes).MaximumLength(200).When(v => v.Scopes != null);
            RuleFor(v => v.IpWhitelist).MaximumLength(200).When(v => v.IpWhitelist != null);
            RuleFor(v => v.ChangedByUserId).NotEmpty();
            RuleFor(v => v.ChangedByUserName).NotEmpty().MaximumLength(200);
    }
}
