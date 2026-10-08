using FluentValidation;

namespace Integrations.Application.Commands;

/// <summary>
/// Validator for UpdateApiKeyCommandValidator.
/// </summary>
public sealed class UpdateApiKeyCommandValidator : AbstractValidator<UpdateApiKeyCommand>
{
    public UpdateApiKeyCommandValidator()
    {
            RuleFor(v => v.KeyId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.TenantId).NotEmpty();
            RuleFor(v => v.Name).MaximumLength(200);
            RuleFor(v => v.Description).MaximumLength(200);
            RuleFor(v => v.Scopes).MaximumLength(200);
            RuleFor(v => v.IpWhitelist).MaximumLength(200);
            RuleFor(v => v.ChangedByUserId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.ChangedByUserName).NotEmpty().MaximumLength(200);
            // RowVersion is commonly required for updates
            // RuleFor(v => v.RowVersion).NotEmpty();
        }
}
