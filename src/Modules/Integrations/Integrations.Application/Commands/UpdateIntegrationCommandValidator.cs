using FluentValidation;

namespace Integrations.Application.Commands;

/// <summary>
/// Validator for UpdateIntegrationCommandValidator.
/// </summary>
public sealed class UpdateIntegrationCommandValidator : AbstractValidator<UpdateIntegrationCommand>
{
    public UpdateIntegrationCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Name).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Description).MaximumLength(200);
            RuleFor(v => v.IsActive).NotNull();
            // RowVersion is commonly required for updates
            // RuleFor(v => v.RowVersion).NotEmpty();
        }
}
